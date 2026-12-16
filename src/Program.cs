using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Yoink;

static class Program
{
	public const string PipeName = "E-Dustries.Yoink";

	[STAThread]
	static int Main(string[] args)
	{
		// Chrome starts native messaging hosts as: Yoink.exe chrome-extension://<id>/ [--parent-window=N]
		if (args.Length > 0 && args[0].StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase))
			return NativeHost.Run();

		var (url, mode) = ParseArgs(args);

		using var mutex = new Mutex(true, "E-Dustries.Yoink.Instance", out bool first);
		if (!first)
		{
			// Already open: hand the link over (or just bring the window up) and quit.
			Deliver(url ?? "", mode ?? "", 2000);
			return 0;
		}

		Application.SetHighDpiMode(HighDpiMode.SystemAware);
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(false);
		Application.Run(new MainForm(url, mode));
		return 0;
	}

	static (string? url, string? mode) ParseArgs(string[] args)
	{
		string? url = null, mode = null;
		for (int i = 0; i < args.Length; i++)
		{
			if (args[i] == "--mode" && i + 1 < args.Length) mode = args[++i];
			else if (args[i].StartsWith("http", StringComparison.OrdinalIgnoreCase)) url = args[i];
		}
		return (url, mode);
	}

	/// <summary>Send "mode\turl" to the running window. Returns false if nobody is listening.</summary>
	public static bool Deliver(string url, string mode, int timeoutMs)
	{
		try
		{
			using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
			pipe.Connect(timeoutMs);
			var bytes = Encoding.UTF8.GetBytes(mode + "\t" + url + "\n");
			pipe.Write(bytes, 0, bytes.Length);
			pipe.Flush();
			return true;
		}
		catch { return false; }
	}
}

/// <summary>Chrome native-messaging host: read one {url, mode} message, pass it to the window, reply, exit.</summary>
static class NativeHost
{
	static void Log(string s)
	{
		try { File.AppendAllText(Path.Combine(Paths.Root, "chrome-host.log"), $"{DateTime.Now:HH:mm:ss} {s}\r\n"); } catch { }
	}

	public static int Run()
	{
		string reply;
		Log("host started: " + string.Join(" ", Environment.GetCommandLineArgs().Skip(1)));
		try
		{
			using var stdin = Console.OpenStandardInput();
			var lenBuf = ReadExactly(stdin, 4);
			int len = BitConverter.ToInt32(lenBuf, 0);
			if (len <= 0 || len > 1 << 20) throw new InvalidDataException("bad length");
			using var doc = JsonDocument.Parse(ReadExactly(stdin, len));
			string url = doc.RootElement.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
			string mode = doc.RootElement.TryGetProperty("mode", out var m) ? m.GetString() ?? "video" : "video";
			if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException("not a web link");
			mode = mode == "audio" ? "audio" : "video";

			if (!Program.Deliver(url, mode, 300))
			{
				// Window isn't open: start it detached from Chrome's job so it outlives this host process.
				Native.StartDetached(Environment.ProcessPath!, $"--mode {mode} \"{url.Replace("\"", "%22")}\"");
			}
			reply = "{\"ok\":true}";
		}
		catch (Exception ex)
		{
			reply = JsonSerializer.Serialize(new { ok = false, error = ex.Message });
		}

		Log("reply " + reply);
		using var stdout = Console.OpenStandardOutput();
		var body = Encoding.UTF8.GetBytes(reply);
		stdout.Write(BitConverter.GetBytes(body.Length), 0, 4);
		stdout.Write(body, 0, body.Length);
		stdout.Flush();
		return 0;
	}

	static byte[] ReadExactly(Stream s, int n)
	{
		var buf = new byte[n];
		int got = 0;
		while (got < n)
		{
			int r = s.Read(buf, got, n - got);
			if (r <= 0) throw new EndOfStreamException();
			got += r;
		}
		return buf;
	}
}
