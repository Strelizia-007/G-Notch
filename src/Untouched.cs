using System;

// Nobody has touched the keys or the mouse for three seconds: what only watches the person may look less often. The first key or move, seen by the
// two hooks that are there anyway, brings it back to full speed at once. Over an administrator's window the hooks are deaf: there the next slow look does it.
static class Untouched
{
    const double After = 3; static volatile bool on; public static event Action Woke;
    public static bool Now() { return on = Native.IdleSeconds() >= After; }
    public static void Heard() { if (!on) return; on = false; var w = Woke; if (w != null) App.UI.BeginInvoke(w); }   // on a hook's thread, for every key and move
}
