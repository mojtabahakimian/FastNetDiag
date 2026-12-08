using System.Windows.Threading;

namespace FastNetDiag.Infrastructure;

public sealed class UiDispatcher(Dispatcher dispatcher)
{
    public DispatcherTimer StartTimer(TimeSpan interval, EventHandler tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = interval };
        timer.Tick += tick;
        timer.Start();
        return timer;
    }
}
