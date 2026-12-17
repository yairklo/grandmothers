mergeInto(LibraryManager.library, {
  // The vs Bot menu is part of the page (index.html, room.js). Unity calls this
  // each time the menu appears: drop a choice left over from an earlier menu.
  Granny_ReducedMotion: function () {
    return window.GrannyUI.reducedMotion() ? 1 : 0;
  },

  Granny_BotMenu: function () {
    window.GrannyUI.bot();
  },

  // "bot:easy", "bot:medium" or "bot:hard", with "+x" for the Extended rules,
  // or null while nothing has been chosen.
  Granny_BotAction: function () {
    var action = window.GrannyUI.bot();
    if (!action) return 0;
    var size = lengthBytesUTF8(action) + 1;
    var ptr = _malloc(size);
    stringToUTF8(action, ptr, size);
    return ptr;
  }
});
