// Web build only. Used by SoulKeeper.cs.
mergeInto(LibraryManager.library, {
  // Copies the in-memory file system (persistentDataPath) to IndexedDB so saves survive a reload.
  BitSyncFs: function () {
    FS.syncfs(false, function (err) {
      if (err) console.warn("[Soul] Saving to browser storage failed:", err);
    });
  },

  // Calls gameObjectName.methodName() when the tab is hidden or the page is closed.
  BitRegisterHideHandler: function (gameObjectNamePtr, methodNamePtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    var methodName = UTF8ToString(methodNamePtr);
    var onHide = function () { SendMessage(gameObjectName, methodName); };
    document.addEventListener("visibilitychange", function () {
      if (document.visibilityState === "hidden") onHide();
    });
    window.addEventListener("pagehide", onHide);
  }
});
