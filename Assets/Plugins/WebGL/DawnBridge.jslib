mergeInto(LibraryManager.library, {
  // Publishes a JSON snapshot of the game's state for automated playtests.
  DawnPublish: function (pointer) {
    var text = UTF8ToString(pointer);
    try {
      window.dawnState = JSON.parse(text);
    } catch (e) {
      window.dawnStateRaw = text;
    }
  }
});
