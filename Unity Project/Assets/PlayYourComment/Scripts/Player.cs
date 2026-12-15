using UnityEngine;
using UnityEngine.InputSystem;

namespace PlayYourComment
{
    /// <summary>
    /// First-person walking. Computer: W A S D or the arrow keys, Shift to run, mouse to look
    /// (click the game to capture the mouse). Phone: joystick on the left, drag on the right to look.
    /// Always starts in the middle of the world.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Player : MonoBehaviour
    {
        public const float EyeHeight = 1.62f;
        const float WalkSpeed = 1.6f;  // an ordinary walk (CharacterBody plays the walk recording at this pace)
        const float RunSpeed = 3.9f;   // sprint: Shift, or the phone's sprint button (the sprint recording, at this pace)
        const float Gravity = 20f;
        const float JumpSpeed = 6.5f; // about a 1 m hop
        // Degrees per pixel of mouse / finger movement.
        const float MouseLook = 0.12f;
        const float TouchLook = 0.22f;

        public Camera Camera { get; private set; }
        public TouchControls touch;

        CharacterController m_Controller;
        CharacterBody m_Body;
        Footsteps m_Footsteps;
        float m_Yaw, m_Pitch, m_FallSpeed;
        /// <summary>Which way you face (degrees) and how fast you move along the ground (m/s), shared online.</summary>
        public float Yaw => m_Yaw;
        public float GroundSpeed { get; private set; }
        /// <summary>Which of the characters you are (CharacterBody.Characters): picked in Settings (at random at first), shared online.</summary>
        public int Character { get; private set; }
        // The one you picked; the owner's special one only counts once you're proved to be the owner.
        int m_Wanted;
        /// <summary>The character others see you as: the one you picked (they check the owner's one themselves).</summary>
        public int SharedCharacter => m_Wanted;
        CharacterPreview m_Preview;
        float m_Sensitivity = 1f;
        // A jump pressed a moment before landing still happens on landing (so presses aren't lost).
        const float JumpBuffer = 0.2f;
        float m_JumpUntil = -1f;

        /// <summary>Jump (the phone's jump button calls this; on computer it's Space).</summary>
        public void Jump() => m_JumpUntil = Time.time + JumpBuffer;

        /// <summary>
        /// Puts you back at the start: the middle of the world, facing ahead. Used whenever you
        /// switch between the online and offline worlds (they're two separate places).
        /// </summary>
        public void ReturnToStart()
        {
            m_Controller.enabled = false;
            transform.SetPositionAndRotation(BrickPlatform.Start, Quaternion.identity);
            m_Controller.enabled = true;
            m_Yaw = 0f;
            m_Pitch = 0f;
            m_FallSpeed = 0f;
            GroundSpeed = 0f;
            Camera.transform.localRotation = Quaternion.identity;
        }

        // Called by the page's Settings panel (index.html) through SendMessage.
        public void SetFieldOfView(float degrees) => Camera.fieldOfView = Mathf.Clamp(degrees, 50f, 110f);
        public void SetSensitivity(float multiplier) => m_Sensitivity = Mathf.Clamp(multiplier, 0.1f, 5f);
        // Settings' Character tab: which character you are, and the turnable picture of it.
        public void SetCharacter(int character)
        {
            m_Wanted = CharacterBody.Valid(character);
            if (m_Preview != null) m_Preview.Wear(CharacterBody.Valid(m_Wanted, Online.IAmOwner));
        }
        public void PreviewShow(string rect)
        {
            if (m_Preview == null) m_Preview = gameObject.AddComponent<CharacterPreview>();
            m_Preview.Show(CharacterBody.Valid(m_Wanted, Online.IAmOwner), rect);
            ShowTouchControls(false); // (the phone's buttons would show through the see-through panel)
        }
        public void PreviewHide() { if (m_Preview != null) m_Preview.Hide(); ShowTouchControls(true); }
        void ShowTouchControls(bool shown) { if (touch != null && touch.TryGetComponent<Canvas>(out var c)) c.enabled = shown; }
        public void PreviewTurn(float pixels) { if (m_Preview != null) m_Preview.Turn(pixels); }

        public static Player Create()
        {
            var go = new GameObject("Player");
            go.transform.position = BrickPlatform.Start; // the middle of the world, on the brick platform
            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.03f;
            controller.stepOffset = 0.35f;
            var player = go.AddComponent<Player>();
            player.m_Controller = controller;

            var cam = new GameObject("Camera");
            cam.tag = "MainCamera";
            cam.transform.SetParent(go.transform, false);
            cam.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            player.Camera = cam.AddComponent<Camera>();
            player.Camera.fieldOfView = 70f;
            player.Camera.nearClipPlane = 0.05f;
            player.Camera.farClipPlane = 450f;
            player.Camera.clearFlags = CameraClearFlags.SolidColor;
            player.Camera.backgroundColor = RenderSettings.fogColor;
            cam.AddComponent<AudioListener>();

            // Your own body: you see its shadow (the camera sits inside its head).
            player.Character = player.m_Wanted = CharacterBody.RandomCharacter();
            player.m_Body = CharacterBody.Create(go.transform, shadowOnly: true, player.Character);
            player.m_Footsteps = Footsteps.Create(go);
            if (player.m_Body != null) player.m_Footsteps.FollowFeet(player.m_Body.transform);
            return player;
        }

        void Update()
        {
            // The character you picked (the owner's special one only once the page has proved it's you).
            int want = CharacterBody.Valid(m_Wanted, Online.IAmOwner);
            if (want != Character) Wear(want);
            if (WebPage.Covered) return; // still on the Enter screen

            Look();
            Move();
        }

        void Wear(int character)
        {
            var body = CharacterBody.Create(transform, shadowOnly: true, character);
            if (body == null) return;
            if (m_Body != null) Destroy(m_Body.gameObject);
            m_Body = body;
            Character = character;
            m_Footsteps.FollowFeet(m_Body.transform);
        }

        void Look()
        {
            Vector2 turn = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null && MouseCaptured())
                turn += mouse.delta.ReadValue() * (MouseLook * m_Sensitivity);
            if (touch != null && touch.LookPad != null)
                turn += touch.LookPad.ConsumeDelta() * (TouchLook * m_Sensitivity);

            m_Yaw += turn.x;
            m_Pitch = Mathf.Clamp(m_Pitch - turn.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, m_Yaw, 0f);
            Camera.transform.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        // In the browser the page captures the mouse when you click the game (index.html).
        // In the Unity editor: click to capture, Escape to let go.
        bool MouseCaptured()
        {
            if (WebPage.InBrowser) return WebPage.PointerLocked;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return false;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            else if (mouse.leftButton.wasPressedThisFrame && (touch == null || !touch.isActiveAndEnabled)) Cursor.lockState = CursorLockMode.Locked;
            return Cursor.lockState == CursorLockMode.Locked;
        }

        void Move()
        {
            Vector2 input = Vector2.zero;
            bool run = false;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) input.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) input.y -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) input.x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) input.x -= 1f;
                run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                if (k.spaceKey.wasPressedThisFrame) Jump();
                input = Vector2.ClampMagnitude(input, 1f);
            }

            if (touch != null && touch.TakeJump()) Jump();
            // Holding Space (or the phone's jump button) keeps jumping, each time you land.
            bool jumpHeld = (k != null && k.spaceKey.isPressed) || (touch != null && touch.JumpHeld);
            float speed = run ? RunSpeed : WalkSpeed;
            if (touch != null && touch.Joystick != null && touch.Joystick.Value.sqrMagnitude > 0.0001f)
            {
                // Phone: push the stick a little to walk slowly, all the way out to run.
                Vector2 stick = touch.Joystick.Value;
                input = stick.normalized;
                float push = Mathf.Clamp01(stick.magnitude / 0.9f);
                speed = (touch.Sprinting ? RunSpeed : WalkSpeed) * push; // push a little to go slowly
            }

            Vector3 move = (transform.forward * input.y + transform.right * input.x) * speed;
            bool grounded = m_Controller.isGrounded;
            if ((jumpHeld || Time.time < m_JumpUntil) && grounded) { m_FallSpeed = -JumpSpeed; grounded = false; m_JumpUntil = -1f; }
            m_FallSpeed = grounded ? 1f : m_FallSpeed + Gravity * Time.deltaTime;
            move.y = -m_FallSpeed;
            m_Controller.Move(move * Time.deltaTime);

            Vector3 v = m_Controller.velocity;
            float groundSpeed = new Vector2(v.x, v.z).magnitude;
            GroundSpeed = groundSpeed;
            if (m_Body != null) m_Body.SetSpeed(groundSpeed);
            if (m_Footsteps != null) m_Footsteps.Step(groundSpeed, m_Controller.isGrounded, WalkSpeed, RunSpeed);
        }
    }
}
