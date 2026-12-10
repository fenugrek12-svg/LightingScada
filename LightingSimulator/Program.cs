using LightingSimulator;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("==============================================================");
Console.WriteLine(" Симулятор: автоматизована система освітлення будівлі (вар. 4)");
Console.WriteLine("==============================================================");

// Адресу брокера можна передати аргументами: LightingSimulator.exe 127.0.0.1 1883
string host = args.Length > 0 ? args[0] : "127.0.0.1";
int port = args.Length > 1 && int.TryParse(args[1], out int p) ? p : 1883;

Simulator.PrintHelp();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var simulator = new Simulator(host, port);
await simulator.RunAsync(cts.Token);

Console.WriteLine("Симулятор зупинено.");
