using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Yoink;

/// <summary>Updates bin\yt-dlp.exe from the official GitHub release only, verified against its SHA2-256SUMS.</summary>
static class Updater
{
	const string Repo = "https://github.com/yt-dlp/yt-dlp/releases/download/";

	public static async Task<string> CurrentVersionAsync()
	{
		try
		{
			var psi = new ProcessStartInfo(Paths.YtDlp, "--version")
			{ UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
			using var p = Process.Start(psi)!;
			string v = (await p.StandardOutput.ReadToEndAsync()).Trim();
			await p.WaitForExitAsync();
			return v;
		}
		catch { return "missing"; }
	}

	/// <summary>Returns a human message. Throws on failure.</summary>
	public static async Task<string> UpdateAsync(string current)
	{
		using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
		http.DefaultRequestHeaders.UserAgent.ParseAdd("E-Dustries-Yoink/1.0");

		using var doc = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest"));
		string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? throw new Exception("no release tag");
		if (tag == current) return $"Already the newest ({tag}).";

		string sums = await http.GetStringAsync(Repo + tag + "/SHA2-256SUMS");
		string? expected = sums.Split('\n')
			.Select(l => l.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
			.FirstOrDefault(p => p.Length == 2 && p[1].TrimStart('*') == "yt-dlp.exe")?[0];
		if (expected == null) throw new Exception("release has no checksum for yt-dlp.exe");

		byte[] exe = await http.GetByteArrayAsync(Repo + tag + "/yt-dlp.exe");
		string actual = Convert.ToHexString(SHA256.HashData(exe)).ToLowerInvariant();
		if (actual != expected.ToLowerInvariant())
			throw new Exception("checksum mismatch, kept the old version (download was damaged or tampered with)");

		Directory.CreateDirectory(Paths.Bin);
		string tmp = Paths.YtDlp + ".new";
		await File.WriteAllBytesAsync(tmp, exe);
		File.Move(tmp, Paths.YtDlp, overwrite: true);
		return current == "missing" ? $"Got yt-dlp {tag} (SHA-256 verified)." : $"Updated {current} → {tag} (SHA-256 verified).";
	}

	const string FfRepo = "https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/";
	const string FfZip = "ffmpeg-master-latest-win64-gpl-shared.zip";

	/// <summary>
	/// Downloads FFmpeg from yt-dlp's own FFmpeg-Builds release on GitHub, checks it against that release's
	/// checksums.sha256, and unpacks its bin\ (ffmpeg.exe, ffprobe.exe, DLLs) plus LICENSE.txt into bin\ffmpeg.
	/// Reports progress as text. Throws on failure and leaves any older copy alone.
	/// </summary>
	public static async Task<string> GetFfmpegAsync(IProgress<string> progress)
	{
		using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
		http.DefaultRequestHeaders.UserAgent.ParseAdd("E-Dustries-Yoink/1.0");

		string sums = await http.GetStringAsync(FfRepo + "checksums.sha256");
		string? expected = sums.Split('\n')
			.Select(l => l.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
			.FirstOrDefault(p => p.Length == 2 && p[1].TrimStart('*') == FfZip)?[0];
		if (expected == null) throw new Exception("the FFmpeg release has no checksum for " + FfZip);

		Directory.CreateDirectory(Paths.Bin);
		string zipPath = Path.Combine(Paths.Bin, "ffmpeg-download.zip");
		try
		{
			using (var resp = await http.GetAsync(FfRepo + FfZip, HttpCompletionOption.ResponseHeadersRead))
			{
				resp.EnsureSuccessStatusCode();
				long total = resp.Content.Headers.ContentLength ?? -1;
				using var src = await resp.Content.ReadAsStreamAsync();
				using var dst = File.Create(zipPath);
				var buf = new byte[1 << 16];
				long got = 0; int lastPct = -1, n;
				while ((n = await src.ReadAsync(buf)) > 0)
				{
					await dst.WriteAsync(buf.AsMemory(0, n));
					got += n;
					int pct = total > 0 ? (int)(got * 100 / total) : -1;
					if (pct != lastPct) { lastPct = pct; progress.Report(total > 0 ? $"Downloading FFmpeg… {pct}% of {Job.Size(total)}" : $"Downloading FFmpeg… {Job.Size(got)}"); }
				}
			}

			progress.Report("Checking FFmpeg's SHA-256…");
			string actual;
			using (var fs = File.OpenRead(zipPath)) actual = Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
			if (actual != expected.ToLowerInvariant())
				throw new Exception("checksum mismatch, didn't install it (download was damaged or tampered with)");

			progress.Report("Unpacking FFmpeg…");
			string fresh = Paths.FfmpegDir + ".new";
			if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
			Directory.CreateDirectory(fresh);
			await Task.Run(() =>
			{
				using var zip = ZipFile.OpenRead(zipPath);
				foreach (var e in zip.Entries)
				{
					string full = e.FullName.Replace('\\', '/');
					bool inBin = full.Contains("/bin/") && e.Name.Length > 0
						&& !e.Name.Equals("ffplay.exe", StringComparison.OrdinalIgnoreCase);   // the player isn't needed
					bool licence = e.Name.Equals("LICENSE.txt", StringComparison.OrdinalIgnoreCase);
					if (inBin || licence) e.ExtractToFile(Path.Combine(fresh, e.Name), overwrite: true);
				}
			});
			if (!File.Exists(Path.Combine(fresh, "ffmpeg.exe"))) throw new Exception("the FFmpeg zip had no ffmpeg.exe in it");
			if (Directory.Exists(Paths.FfmpegDir)) Directory.Delete(Paths.FfmpegDir, true);
			Directory.Move(fresh, Paths.FfmpegDir);
			return "Got FFmpeg (SHA-256 verified).";
		}
		finally
		{
			try { File.Delete(zipPath); } catch { }
		}
	}
}
