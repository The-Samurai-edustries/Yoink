using System.Diagnostics;
using System.Text;

namespace Yoink;

enum JobState { Queued, Running, Done, Failed, Cancelled }

/// <summary>One link → one yt-dlp run. Events fire on a background thread; the UI marshals them.</summary>
sealed class Job
{
	public string Url { get; }
	public string Mode { get; }
	public string Quality { get; }
	public string Folder { get; }
	public JobState State { get; private set; } = JobState.Queued;
	public string Title { get; private set; }
	public string? FilePath { get; private set; }
	public double Percent { get; private set; }
	public string Status { get; private set; } = "Waiting…";
	public event Action<Job>? Changed;

	Process? proc;
	readonly StringBuilder log = new();
	string? lastError;
	string? staging;
	int part;

	public Job(string url, string mode, string quality, string folder)
	{
		Url = url; Mode = mode; Quality = quality; Folder = folder;
		Title = url;
	}

	public Task RunAsync()
	{
		State = JobState.Running;   // set synchronously so the queue never starts two at once
		return Task.Run(Run);
	}

	void Run()
	{
		Set("Starting…");
		try
		{
			Directory.CreateDirectory(Folder);
			// Each job downloads into its own hidden staging folder (same drive, so the final move is instant),
			// then lands in Folder under a free name. Two videos with the same title no longer clobber/skip each other.
			var stagingRoot = Path.Combine(Folder, ".yoink-staging");
			staging = Path.Combine(stagingRoot, Guid.NewGuid().ToString("N")[..8]);
			Directory.CreateDirectory(staging);
			try { File.SetAttributes(stagingRoot, File.GetAttributes(stagingRoot) | FileAttributes.Hidden); } catch { }
			var psi = new ProcessStartInfo(Paths.YtDlp)
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardOutputEncoding = Encoding.UTF8,
				StandardErrorEncoding = Encoding.UTF8,
				WorkingDirectory = staging,
			};
			psi.Environment["PYTHONIOENCODING"] = "utf-8";
			foreach (var a in BuildArgs()) psi.ArgumentList.Add(a);

			proc = Process.Start(psi)!;
			proc.OutputDataReceived += (_, e) => { if (e.Data != null) OnLine(e.Data); };
			proc.ErrorDataReceived += (_, e) => { if (e.Data != null) OnLine(e.Data); };
			proc.BeginOutputReadLine();
			proc.BeginErrorReadLine();
			proc.WaitForExit();

			if (State == JobState.Cancelled) { Set("Cancelled"); return; }
			if (proc.ExitCode == 0 && FilePath != null && File.Exists(FilePath))
			{
				FilePath = MoveToFreeName(FilePath, Folder);
				State = JobState.Done;
				Percent = 100;
				Set("Done · " + Size(new FileInfo(FilePath).Length));
			}
			else
			{
				State = JobState.Failed;
				Set(Friendly(lastError) ?? $"yt-dlp stopped (code {proc.ExitCode})");
				WriteLog();
			}
		}
		catch (Exception ex)
		{
			State = JobState.Failed;
			Set("Couldn't start yt-dlp: " + ex.Message);
		}
		finally
		{
			CleanStaging();
		}
	}

	/// <summary>Move a finished file into the folder as "Name.mp4", or "Name (2).mp4", "Name (3).mp4"… if taken.</summary>
	static string MoveToFreeName(string src, string folder)
	{
		string stem = Path.GetFileNameWithoutExtension(src), ext = Path.GetExtension(src);
		string dest = Path.Combine(folder, stem + ext);
		for (int n = 2; File.Exists(dest); n++)
			dest = Path.Combine(folder, $"{stem} ({n}){ext}");
		File.Move(src, dest);
		return dest;
	}

	void CleanStaging()
	{
		if (staging == null) return;
		try { Directory.Delete(staging, true); } catch { }
		try
		{
			var root = Path.GetDirectoryName(staging)!;
			if (Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
		}
		catch { }
	}

	public void Cancel()
	{
		if (State == JobState.Queued) { State = JobState.Cancelled; Set("Cancelled"); return; }
		if (State != JobState.Running) return;
		State = JobState.Cancelled;
		try { proc?.Kill(entireProcessTree: true); } catch { }
	}

	List<string> BuildArgs()
	{
		var a = new List<string>
		{
			"--ignore-config", "--encoding", "utf-8", "--no-playlist", "--no-mtime", "--embed-metadata",
			// Facebook titles look like "1.1M views · 4.9K reactions | Actual title | Page": keep the real part.
			"--replace-in-metadata", "title", @"^[\d.,]+[KMB]? views · [\d.,]+[KMB]? reactions \| ", "",
			"--newline", "--progress", "--color", "no_color",
			"-P", staging!, "-o", "%(title).150B.%(ext)s",
			"--print", "before_dl:YOINK-TITLE %(title)s",
			"--print", "after_move:YOINK-FILE %(filepath)s",
			"--progress-template", "download:YOINK-PROG %(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
			"--progress-template", "postprocess:YOINK-POST %(progress.postprocessor)s",
		};
		var ff = Paths.Ffmpeg();
		if (ff != null) a.AddRange(new[] { "--ffmpeg-location", ff });
		var node = Paths.Node();
		if (node != null) a.AddRange(new[] { "--js-runtimes", "node:" + node });

		if (Mode == "audio")
		{
			a.AddRange(new[] { "-f", "ba/b", "-x", "--audio-format", "mp3", "--audio-quality", "0", "--embed-thumbnail" });
		}
		else
		{
			// Highest resolution up to the cap, then prefer H.264 + AAC so the MP4 plays everywhere.
			string res = Quality == "best" ? "res" : "res:" + Quality;
			a.AddRange(new[] { "-f", "bv*+ba/b", "-S", res + ",vcodec:h264,acodec:aac", "--merge-output-format", "mp4" });
		}
		a.Add("--");
		a.Add(Url);
		return a;
	}

	void OnLine(string line)
	{
		lock (log) { log.AppendLine(line); }
		if (line.StartsWith("YOINK-TITLE "))
		{
			Title = line[12..].Trim();
			part = 0;
			Set("Downloading…");
		}
		else if (line.StartsWith("YOINK-PROG "))
		{
			var p = line[11..].Split('|');
			if (p.Length >= 3 && double.TryParse(p[0].Trim().TrimEnd('%'), System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out var pct))
			{
				if (pct < Percent - 50) part++;   // second stream (audio after video) restarted at 0
				Percent = pct;
				string eta = p[2].Trim();
				string extra = part > 0 ? " · audio" : "";
				Set($"{pct:0}% · {p[1].Trim()}{(eta is "" or "N/A" or "Unknown" ? "" : " · " + eta + " left")}{extra}");
			}
		}
		else if (line.StartsWith("YOINK-POST "))
		{
			string pp = line[11..].Trim();
			Set(pp switch
			{
				"Merger" => "Gluing video + audio…",
				"ExtractAudio" => "Making the MP3…",
				"EmbedThumbnail" => "Adding cover art…",
				"Metadata" or "FFmpegMetadata" => "Tagging…",
				_ => "Finishing up…",
			});
		}
		else if (line.StartsWith("YOINK-FILE "))
		{
			FilePath = line[11..].Trim();
		}
		else if (line.StartsWith("ERROR:"))
		{
			lastError = line[6..].Trim();
		}
		else if (line.Contains("has already been downloaded"))
		{
			Set("Already had it");
		}
	}

	static string? Friendly(string? err)
	{
		if (err == null) return null;
		string e = err.ToLowerInvariant();
		if (e.Contains("drm")) return "DRM-protected: this site can't be downloaded.";
		if (e.Contains("unsupported url")) return "Yoink doesn't know this site (or it's not a video page).";
		if (e.Contains("sign in") || e.Contains("login") || e.Contains("log in") || e.Contains("private"))
			return "Needs a login (private/age-gated). " + Short(err);
		if (e.Contains("http error 403") || e.Contains("unable to extract") || e.Contains("nsig"))
			return "Site changed? Try Update yt-dlp. " + Short(err);
		return Short(err);
	}

	static string Short(string s) => s.Length > 160 ? s[..157] + "…" : s;

	void WriteLog()
	{
		try { lock (log) File.WriteAllText(Paths.Log, Url + "\r\n\r\n" + log); } catch { }
	}

	void Set(string status)
	{
		Status = status;
		Changed?.Invoke(this);
	}

	public static string Size(long b) => b switch
	{
		>= 1L << 30 => $"{b / (double)(1L << 30):0.0} GB",
		>= 1L << 20 => $"{b / (double)(1L << 20):0.0} MB",
		_ => $"{b / 1024.0:0} KB",
	};
}
