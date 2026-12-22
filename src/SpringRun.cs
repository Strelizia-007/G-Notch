using System;
using System.Windows;
using System.Windows.Media;

// Steps something along with the screen until it says that it rests, then lets go: at rest nothing runs. With Windows' animation effects off it is simply there.
sealed class SpringRun
{
    readonly Func<double, bool> step; bool on; TimeSpan last;
    public SpringRun(Func<double, bool> step) { this.step = step; }   // gets the seconds since the last step, answers whether anything still moves
    public void Go()
    {
        if (on) return; if (!SystemParameters.ClientAreaAnimation) { for (int i = 0; i < 600 && step(.02); i++) { } return; }
        on = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame;
    }
    public void Stop() { if (!on) return; on = false; CompositionTarget.Rendering -= Frame; }
    void Frame(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (last != TimeSpan.Zero && (now - last).TotalSeconds < .011) return;   // at most about 90 steps a second
        double dt = last == TimeSpan.Zero ? .008 : Math.Min(.05, (now - last).TotalSeconds); last = now; if (!step(dt)) Stop();
    }
}
