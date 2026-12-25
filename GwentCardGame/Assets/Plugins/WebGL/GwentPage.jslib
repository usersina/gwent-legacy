// The page around the game: reloaded for an update (Gwent.Updates.UpdateInstaller), which loads the newest build, and the
// clipboard (Gwent.Core.Clipboard)
mergeInto(LibraryManager.library, {
  GwentReload: function () {
    window.location.reload();
  },

  // The browser's own box, the text in it chosen, when it doesn't let the page write to the clipboard
  GwentCopy: function (text, prompt) {
    var copied = UTF8ToString(text), words = UTF8ToString(prompt);
    var ask = function () { window.prompt(words, copied); };
    if (navigator.clipboard && navigator.clipboard.writeText)
      navigator.clipboard.writeText(copied).catch(ask);
    else
      ask();
  },

  GwentPaste: function (receiver, prompt) {
    var name = UTF8ToString(receiver), words = UTF8ToString(prompt);
    var answer = function (text) { SendMessage(name, 'OnPasted', text || ''); };
    var ask = function () { answer(window.prompt(words, '')); };
    if (navigator.clipboard && navigator.clipboard.readText)
      navigator.clipboard.readText().then(answer, ask);
    else
      ask();
  }
});
