// Passes what player.js saw to G-Notch on this PC and brings back "press the like button" when you clicked it in the notch.
chrome.runtime.onMessage.addListener((song, sender, reply) => {
  fetch('http://127.0.0.1:47617/liked', { method: 'POST', body: JSON.stringify(song) })
    .then(r => r.ok ? r.json() : null).then(reply, () => reply(null));   // null: G-Notch isn't running
  return true;
});
