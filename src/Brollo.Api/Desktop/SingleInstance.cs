namespace Brollo.Api.Desktop;

public static class SingleInstance
{
    // Returns null when Brollo already runs. One that is still stopping gets time to finish.
    public static async Task<IDisposable?> Claim(string address, Func<Task<bool>> isRunning)
    {
        // macOS does not allow slashes in the name.
        var name = $"Brollo {address.Replace('/', '_')}";
        var giveUpAt = DateTime.UtcNow.AddMinutes(1);
        while (true)
        {
            var mutex = new Mutex(false, name, out var isFirst);
            if (isFirst)
            {
                return mutex;
            }

            mutex.Dispose();
            if (await isRunning())
            {
                return null;
            }

            if (DateTime.UtcNow > giveUpAt)
            {
                throw new InvalidOperationException("Another Brollo is still busy. Try again in a few minutes.");
            }

            await Task.Delay(500);
        }
    }
}
