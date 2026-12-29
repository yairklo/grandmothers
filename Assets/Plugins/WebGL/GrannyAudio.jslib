mergeInto(LibraryManager.library, {
  // The page's music button and M key (room.js). Unity's MusicSwitch asks every
  // frame: 1 plays the background music, 0 mutes it. Sound effects are not affected.
  Granny_MusicOn: function () {
    var ui = window.GrannyUI;
    return ui && ui.music ? (ui.music() ? 1 : 0) : 1;
  }
});
