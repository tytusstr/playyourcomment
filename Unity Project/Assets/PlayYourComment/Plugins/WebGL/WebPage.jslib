// Lets the game talk to the web page it runs in (see index.html in WebGLTemplates/PlayYourComment).
mergeInto(LibraryManager.library, {
  // The game is running: the page swaps its loading bar for the Enter button.
  WebPage_Ready: function () {
    if (typeof window.hideLoading === "function") window.hideLoading();
  },

  // 1 while the page's loading / Enter screen still covers the game.
  WebPage_Covered: function () {
    return window.gameCovered ? 1 : 0;
  },

  // 1 while the browser really has the pointer captured.
  WebPage_PointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  },

  // 1 on a phone or tablet.
  WebPage_IsMobile: function () {
    return (typeof window.isMobileDevice === "function" && window.isMobileDevice()) ? 1 : 0;
  },

  // Online or offline, and how many are online (the bottom-left count and Settings).
  WebPage_OnlineState: function (mode, count, max) {
    if (typeof window.onlineState === "function") window.onlineState(UTF8ToString(mode), count, max);
  },

  // A short message on screen.
  WebPage_Notice: function (text) {
    if (typeof window.showNotice === "function") window.showNotice(UTF8ToString(text));
  },

  WebPage_Lost: function (why) {
    if (typeof window.lostConnection === "function") window.lostConnection(UTF8ToString(why));
  },

  // A test room (set only by a copy of the site on this computer).
  WebPage_TestRoom: function () {
    return window.testRoom | 0;
  },

  WebPage_TestMaxPlayers: function () {
    return window.testMaxPlayers | 0;
  },

  // The answer to the page's name check: the cleaned name, or "" if it isn't allowed.
  WebPage_NameChecked: function (name) {
    window.nameChecked = UTF8ToString(name);
  },

  // A name for a name tag (shown with textContent, so it's only ever plain text).
  WebPage_TagName: function (id, name) {
    if (typeof window.tagName === "function") window.tagName(id, UTF8ToString(name));
  },

  // Where the name tags go this frame: [id, x, y, distance] for each.
  WebPage_Tags: function (data, count) {
    if (typeof window.showTags === "function") window.showTags(HEAPF32.subarray(data >> 2, (data >> 2) + count * 4), count);
  },

  // A chat line (shown with textContent, so it's only ever plain text).
  WebPage_ChatLine: function (kind, name, oldName, text, age, crowns) {
    if (typeof window.chatLine === "function") window.chatLine(kind, UTF8ToString(name), UTF8ToString(oldName), UTF8ToString(text), age, crowns);
  },

  WebPage_ChatClear: function () {
    if (typeof window.chatClear === "function") window.chatClear();
  },

  // Your place in the online room (-1: offline): the owner's page uses it to prove who they are.
  WebPage_MyActor: function (actor, session) {
    if (typeof window.myActor === "function") window.myActor(actor, UTF8ToString(session));
  },

  WebPage_CheckOwner: function () {
    if (typeof window.checkOwner === "function") window.checkOwner();
  }
});
