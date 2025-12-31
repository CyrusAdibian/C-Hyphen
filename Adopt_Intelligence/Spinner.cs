using System;
using System.Threading;
using System.Threading.Tasks;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
        private static async Task RunSpinner(string message, CancellationToken token)
        {
            var frames = new[] { '⠋','⠙','⠹','⠸','⠼','⠴','⠦','⠧','⠇','⠏' };
            int idx = 0;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var ch = frames[idx++ % frames.Length];
                    System.Console.Write($"\r{ch} {message}...");
                    await Task.Delay(100, token).ConfigureAwait(false);
                }
            }
            catch (TaskCanceledException) { }
            System.Console.Write("\r" + new string(' ', message.Length + 4) + "\r");
        }
    }
}
