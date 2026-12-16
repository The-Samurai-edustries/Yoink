using System.Text.Json;

namespace Yoink;

static class Paths
{
	/// <summary>The Yoink folder (the exe lives in Root\app).</summary>
	public static readonly string Root = FindRoot();
	public static string Bin => Path.Combine(Root, "bin");
	public static string YtDlp => Path.Combine(Bin, "yt-dlp.exe");
	public static string SettingsFile => Path.Combine(Root, "settings.json");
	public static string Extension => Path.Combine(Root, "chrome-extension");
	public static string HostManifest => Path.Combine(Root, "chrome-host.json");
	public static string Log => Path.Combine(Root, "last-error.log");

	/// <summary>Where "Get FFmpeg" unpacks FFmpeg (ffmpeg.exe + ffprobe.exe + its DLLs).</summary>
	public static string FfmpegDir => Path.Combine(Bin, "ffmpeg");

	/// <summary>The folder holding ffmpeg.exe: bin\ffmpeg, bin\, or anywhere on PATH. Null if none.</summary>
	public static string? Ffmpeg()
	{
		var dirs = new List<string> { FfmpegDir, Bin };
		dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries));
		foreach (var dir in dirs)
		{
			try { if (File.Exists(Path.Combine(dir.Trim().Trim('"'), "ffmpeg.exe"))) return dir.Trim().Trim('"'); }
			catch { }
		}
		return null;
	}

	public static string? Node()
	{
		var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
		return File.Exists(p) ? p : null;
	}

	static string FindRoot()
	{
		var dir = AppContext.BaseDirectory.TrimEnd('\\');
		for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
			if (Directory.Exists(Path.Combine(d.FullName, "chrome-extension")))
				return d.FullName;   // bin\ may not exist yet on a fresh unzip: it's made on first download
		return Path.GetDirectoryName(dir) ?? dir;
	}
}

sealed class Settings
{
	public string SaveFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Yoink");
	public string Mode { get; set; } = "video";      // video | audio
	public string Quality { get; set; } = "best";    // best | 1080 | 720 | 480
	public bool WatchClipboard { get; set; } = true;

	public static Settings Load()
	{
		try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.SettingsFile)) ?? new(); }
		catch { return new(); }
	}

	public void Save()
	{
		try { File.WriteAllText(Paths.SettingsFile, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
		catch { }
	}
}
