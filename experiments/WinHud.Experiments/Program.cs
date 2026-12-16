using System.Text;

namespace WinHud.Experiments;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            return Commands.Run(args, Console.Out);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: " + ex);
            return Commands.Crashed;
        }
    }
}
