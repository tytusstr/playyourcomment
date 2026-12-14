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

  // A test room (set only by a copy of the site on this computer).
  WebPage_TestRoom: function () {
    return window.testRoom | 0;
  },

  WebPage_TestMaxPlayers: function () {
    return window.testMaxPlayers | 0;
  }
});
