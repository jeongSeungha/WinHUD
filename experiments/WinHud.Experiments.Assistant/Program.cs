using System.Text;

namespace WinHud.Experiments.Assistant;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            return Commands.Run(args, Console.Out);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: " + ex.GetType().Name + ": " + ex.Message);
            return Commands.Crashed;
        }
    }
}
