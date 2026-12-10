namespace FinDesk.Web.Services;

public class WebHeaderNotifier
{
    public event Func<Task>? OnStateChanged;

    public async Task NotifyAsync()
    {
        if (OnStateChanged is not null)
            await OnStateChanged.Invoke();
    }
}
