mergeInto(LibraryManager.library, {
  // Adds "vs Bot" to the template's start menu at runtime, so the template
  // files (index.html, room.js, room.css) stay untouched. Clicking it swaps the
  // row for Easy / Medium / Hard / Back. Unity reads the choice with
  // Granny_BotAction. Called each time the menu is shown, to reset the row.
  Granny_BotMenu: function () {
    var menu = document.getElementById('menu');
    if (!menu) return;
    var bot = Module['grannyBot'];
    if (!bot || !document.body.contains(bot.open)) {
      bot = Module['grannyBot'] = { action: null };
      var main = Array.prototype.slice.call(menu.children);

      function button(label, id) {
        var element = document.createElement('button');
        element.type = 'button'; // never submits the room form
        element.textContent = label;
        if (id) element.id = id;
        return element;
      }

      function choose(choosing) {
        main.forEach(function (element) { element.hidden = choosing; });
        bot.open.hidden = choosing;
        bot.levels.forEach(function (element) { element.hidden = !choosing; });
      }

      bot.open = button('vs Bot', 'bot');
      var local = document.getElementById('local');
      menu.insertBefore(bot.open, local && local.parentNode === menu ? local.nextSibling : menu.firstChild);
      bot.open.onclick = function () {
        var notice = document.getElementById('notice');
        if (notice) notice.hidden = true;
        choose(true);
        bot.levels[1].focus({ preventScroll: true });
      };

      bot.levels = ['Easy', 'Medium', 'Hard', 'Back'].map(function (label) {
        var element = button(label);
        element.dataset.bot = label.toLowerCase();
        element.hidden = true;
        menu.appendChild(element);
        element.onclick = function () {
          if (label === 'Back') {
            choose(false);
            bot.open.focus({ preventScroll: true });
            return;
          }
          bot.action = 'bot:' + label.toLowerCase();
          var code = document.getElementById('code');
          if (code) code.blur();
          var canvas = document.getElementById('unity-canvas');
          if (canvas) canvas.focus({ preventScroll: true });
        };
        return element;
      });
      bot.levels[0].className = 'purple';
      bot.levels[2].className = 'yellow';
      bot.reset = function () { choose(false); };
    }
    bot.action = null;
    bot.reset();
  },

  Granny_BotAction: function () {
    var bot = Module['grannyBot'];
    if (!bot || !bot.action) return 0;
    var action = bot.action;
    bot.action = null;
    var size = lengthBytesUTF8(action) + 1;
    var ptr = _malloc(size);
    stringToUTF8(action, ptr, size);
    return ptr;
  }
});
