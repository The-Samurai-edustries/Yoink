using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using Microsoft.Win32;

namespace Yoink;

sealed class MainForm : Form
{
	public static readonly Color Bg = Color.FromArgb(30, 27, 46);
	public static readonly Color Panel2 = Color.FromArgb(40, 36, 60);
	public static readonly Color Fg = Color.FromArgb(237, 231, 255);
	public static readonly Color Accent = Color.FromArgb(138, 92, 246);
	public static readonly Color Dim = Color.FromArgb(160, 150, 195);
	public static readonly Color BtnBg = Color.FromArgb(52, 46, 78);
	public static readonly Color Good = Color.FromArgb(110, 220, 160);
	public static readonly Color Bad = Color.FromArgb(255, 120, 140);

	const string ExtensionId = "ekfpbnempoaonkmoofchkcdchomgpkfl";
	const string HostName = "com.edustries.yoink";

	readonly Settings settings = Settings.Load();
	readonly TextBox urlBox = new();
	readonly Label hint = new(), verLabel = new(), saveLabel = new();
	readonly Button updateBtn, pasteBtn, videoBtn, audioBtn, yoinkBtn, changeBtn, openBtn, chromeBtn;
	readonly Dictionary<string, Button> qualityBtns = new();
	readonly CheckBox watchBox = new();
	readonly Panel list = new();
	readonly Label emptyLabel = new();
	readonly List<Job> jobs = new();
	string ytVersion = "?";
	bool listening;

	public MainForm(string? startUrl, string? startMode)
	{
		Text = "E-Dustries Yoink";
		Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
		BackColor = Bg;
		ForeColor = Fg;
		Font = new Font("Segoe UI", 10f);
		ClientSize = new Size(680, 560);
		MinimumSize = new Size(600, 480);
		StartPosition = FormStartPosition.CenterScreen;

		var title = Lbl("YOINK", 20f, FontStyle.Bold, Accent);
		title.Location = new Point(16, 8);
		var sub = Lbl("E-Dustries · paste a link, get the file", 9.5f, FontStyle.Regular, Dim);
		sub.Location = new Point(118, 22);

		updateBtn = Btn("Update yt-dlp", false, 120, 28);
		updateBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		updateBtn.Location = new Point(ClientSize.Width - 136, 14);
		updateBtn.Click += async (_, _) => await DoUpdate();
		verLabel.AutoSize = true;
		verLabel.Font = new Font("Segoe UI", 8.5f);
		verLabel.ForeColor = Dim;
		verLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		verLabel.TextAlign = ContentAlignment.MiddleRight;

		urlBox.Location = new Point(18, 62);
		urlBox.Size = new Size(ClientSize.Width - 18 - 112, 30);
		urlBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		urlBox.Font = new Font("Segoe UI", 12f);
		urlBox.BackColor = BtnBg;
		urlBox.ForeColor = Fg;
		urlBox.BorderStyle = BorderStyle.FixedSingle;
		urlBox.PlaceholderText = "Paste a video link here…";
		urlBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Enqueue(); } };

		pasteBtn = Btn("Paste", false, 86, 30);
		pasteBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		pasteBtn.Location = new Point(ClientSize.Width - 104, 62);
		pasteBtn.Click += (_, _) => { var t = SafeClipboardText(); if (t != null) urlBox.Text = t.Trim(); urlBox.Focus(); };

		hint.Location = new Point(18, 96);
		hint.AutoSize = true;
		hint.Font = new Font("Segoe UI", 8.5f, FontStyle.Italic);
		hint.ForeColor = Dim;

		videoBtn = Btn("🎬 Video", false, 96, 34);
		videoBtn.Location = new Point(18, 120);
		videoBtn.Click += (_, _) => SetMode("video");
		audioBtn = Btn("🎵 Audio only", false, 120, 34);
		audioBtn.Location = new Point(116, 120);
		audioBtn.Click += (_, _) => SetMode("audio");

		int qx = 254;
		foreach (var (key, label) in new[] { ("best", "Best"), ("1080", "1080p"), ("720", "720p"), ("480", "480p") })
		{
			var b = Btn(label, false, 62, 34);
			b.Location = new Point(qx, 120);
			qx += 64;
			b.Click += (_, _) => SetQuality(key);
			qualityBtns[key] = b;
		}

		yoinkBtn = Btn("Yoink!", true, 120, 42);
		yoinkBtn.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
		yoinkBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		yoinkBtn.Location = new Point(ClientSize.Width - 138, 116);
		yoinkBtn.Click += (_, _) => Enqueue();

		saveLabel.Location = new Point(18, 172);
		saveLabel.Size = new Size(ClientSize.Width - 18 - 230, 22);
		saveLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		saveLabel.ForeColor = Dim;
		saveLabel.Font = new Font("Segoe UI", 9f);
		saveLabel.AutoEllipsis = true;

		changeBtn = Btn("Change…", false, 90, 28);
		changeBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		changeBtn.Location = new Point(ClientSize.Width - 210, 168);
		changeBtn.Click += (_, _) => ChangeFolder();
		openBtn = Btn("Open folder", false, 102, 28);
		openBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		openBtn.Location = new Point(ClientSize.Width - 116, 168);
		openBtn.Click += (_, _) => { Directory.CreateDirectory(settings.SaveFolder); Shell("explorer.exe", $"\"{settings.SaveFolder}\""); };

		watchBox.Text = "Auto-fill links I copy";
		watchBox.AutoSize = true;
		watchBox.Location = new Point(18, 206);
		watchBox.ForeColor = Dim;
		watchBox.Font = new Font("Segoe UI", 9f);
		watchBox.Checked = settings.WatchClipboard;
		watchBox.CheckedChanged += (_, _) => { settings.WatchClipboard = watchBox.Checked; settings.Save(); };

		chromeBtn = Btn("Chrome right-click setup…", false, 200, 28);
		chromeBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		chromeBtn.Location = new Point(ClientSize.Width - 216, 202);
		chromeBtn.Click += (_, _) => ChromeSetup();

		list.Location = new Point(18, 242);
		list.Size = new Size(ClientSize.Width - 36, ClientSize.Height - 242 - 14);
		list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		list.AutoScroll = true;
		list.BackColor = Panel2;

		emptyLabel.Text = "Downloads show up here.\r\nNo tracking, no accounts: Yoink only talks to the site you paste\r\nand, when you hit Get/Update, to github.com/yt-dlp.";
		emptyLabel.Dock = DockStyle.Fill;
		emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
		emptyLabel.ForeColor = Dim;
		emptyLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Italic);
		list.Controls.Add(emptyLabel);

		Controls.AddRange(new Control[] { title, sub, updateBtn, verLabel, urlBox, pasteBtn, hint, videoBtn, audioBtn,
			yoinkBtn, saveLabel, changeBtn, openBtn, watchBox, chromeBtn, list });
		Controls.AddRange(qualityBtns.Values.ToArray<Control>());

		SetMode(settings.Mode);
		SetQuality(settings.Quality);
		UpdateSaveLabel();
		PlaceVersion();
		Resize += (_, _) => PlaceVersion();

		Load += async (_, _) =>
		{
			Native.AddClipboardFormatListener(Handle);
			StartPipeServer();
			if (startUrl != null) AddJob(startUrl, startMode == "audio" ? "audio" : startMode == "video" ? "video" : settings.Mode);
			ytVersion = await Updater.CurrentVersionAsync();
			verLabel.Text = "yt-dlp " + ytVersion;
			PlaceVersion();
			RefreshUpdateButton();
			if (NeedsSetup()) ShowHint(SetupHint, Bad);
		};
		FormClosing += OnClosing;
	}

	// ---------- UI helpers ----------

	static Label Lbl(string text, float size, FontStyle style, Color color) => new()
	{
		Text = text, AutoSize = true, Font = new Font("Segoe UI", size, style), ForeColor = color, BackColor = Color.Transparent,
	};

	public static Button Btn(string text, bool primary, int w, int h)
	{
		var b = new Button
		{
			Text = text, Size = new Size(w, h), FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
			BackColor = primary ? Accent : BtnBg, ForeColor = Fg, Cursor = Cursors.Hand,
			Font = new Font("Segoe UI", 9.5f, primary ? FontStyle.Bold : FontStyle.Regular),
		};
		b.FlatAppearance.BorderColor = Accent;
		b.FlatAppearance.BorderSize = primary ? 0 : 1;
		return b;
	}

	void PlaceVersion() => verLabel.Location = new Point(updateBtn.Left - verLabel.Width - 8, 20);

	void SetMode(string mode)
	{
		settings.Mode = mode == "audio" ? "audio" : "video";
		settings.Save();
		videoBtn.BackColor = settings.Mode == "video" ? Accent : BtnBg;
		audioBtn.BackColor = settings.Mode == "audio" ? Accent : BtnBg;
		foreach (var b in qualityBtns.Values) b.Enabled = settings.Mode == "video";
		SetQuality(settings.Quality);
	}

	void SetQuality(string q)
	{
		if (!qualityBtns.ContainsKey(q)) q = "best";
		settings.Quality = q;
		settings.Save();
		foreach (var (k, b) in qualityBtns)
		{
			bool on = k == q && settings.Mode == "video";
			b.BackColor = on ? Accent : BtnBg;
			b.ForeColor = settings.Mode == "video" ? Fg : Color.FromArgb(100, 92, 130);
		}
	}

	void UpdateSaveLabel() => saveLabel.Text = "Save to:  " + settings.SaveFolder;

	void ShowHint(string text, Color? color = null)
	{
		hint.Text = text;
		hint.ForeColor = color ?? Dim;
	}

	void ChangeFolder()
	{
		using var dlg = new FolderBrowserDialog { SelectedPath = settings.SaveFolder, Description = "Where should Yoink save downloads?", UseDescriptionForTitle = true };
		if (dlg.ShowDialog(this) == DialogResult.OK)
		{
			settings.SaveFolder = dlg.SelectedPath;
			settings.Save();
			UpdateSaveLabel();
		}
	}

	public static void Shell(string file, string args = "")
	{
		try { Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true }); } catch { }
	}

	// ---------- jobs ----------

	static bool IsUrl(string? s)
	{
		if (string.IsNullOrWhiteSpace(s)) return false;
		s = s.Trim();
		return !s.Any(char.IsWhiteSpace) && Uri.TryCreate(s, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https");
	}

	void Enqueue()
	{
		string url = urlBox.Text.Trim();
		if (!IsUrl(url)) { ShowHint("That doesn't look like a web link (needs http:// or https://).", Bad); return; }
		AddJob(url, settings.Mode);
		urlBox.Clear();
	}

	const string SetupHint = "First run: hit Get yt-dlp + FFmpeg (top right). ~95 MB from GitHub, SHA-256 checked.";

	void AddJob(string url, string mode)
	{
		if (NeedsSetup()) { urlBox.Text = url; ShowHint(SetupHint, Bad); return; }
		var job = new Job(url, mode, settings.Quality, settings.SaveFolder);
		jobs.Add(job);
		emptyLabel.Visible = false;
		var row = new JobRow(job, this) { Dock = DockStyle.Top };
		list.Controls.Add(row);
		row.BringToFront();   // newest at the top (Dock=Top stacks in reverse z-order)
		list.ScrollControlIntoView(row);
		job.Changed += j => { if (!IsDisposed) BeginInvoke(() => { row.Refresh(); if (j.State is not JobState.Running and not JobState.Queued) StartNext(); }); };
		ShowHint(mode == "audio" ? "Grabbing audio…" : "Grabbing video…");
		StartNext();
	}

	public void Retry(JobRow row, Job old)
	{
		list.Controls.Remove(row);
		row.Dispose();
		jobs.Remove(old);
		AddJob(old.Url, old.Mode);
	}

	public void RemoveRow(JobRow row, Job job)
	{
		list.Controls.Remove(row);
		row.Dispose();
		jobs.Remove(job);
		if (jobs.Count == 0) emptyLabel.Visible = true;
	}

	void StartNext()
	{
		if (jobs.Any(j => j.State == JobState.Running)) return;
		var next = jobs.FirstOrDefault(j => j.State == JobState.Queued);
		if (next != null) _ = next.RunAsync();
	}

	// ---------- update ----------

	/// <summary>Reports right away on the caller's (UI) thread. Progress&lt;T&gt; posts instead, so a late
	/// "Unpacking…" could land after the final "Got FFmpeg" message and hide it.</summary>
	sealed class NowProgress(Action<string> show) : IProgress<string>
	{
		public void Report(string value) => show(value);
	}

	static bool NeedsSetup() => !File.Exists(Paths.YtDlp) || Paths.Ffmpeg() == null;

	/// <summary>"Get yt-dlp + FFmpeg" while either is missing, "Update yt-dlp" once both are there.</summary>
	void RefreshUpdateButton()
	{
		bool setup = NeedsSetup();
		updateBtn.Text = setup ? "Get yt-dlp + FFmpeg" : "Update yt-dlp";
		updateBtn.Width = setup ? 160 : 120;
		updateBtn.BackColor = setup ? Accent : BtnBg;
		updateBtn.Left = ClientSize.Width - updateBtn.Width - 16;
		PlaceVersion();
	}

	async Task DoUpdate()
	{
		if (jobs.Any(j => j.State == JobState.Running)) { ShowHint("Wait for the current download to finish, then update.", Bad); return; }
		updateBtn.Enabled = false;
		var said = new List<string>();
		try
		{
			ShowHint("Checking github.com/yt-dlp for a new release…");
			said.Add(await Updater.UpdateAsync(ytVersion));
			ytVersion = await Updater.CurrentVersionAsync();
			verLabel.Text = "yt-dlp " + ytVersion;
			PlaceVersion();
			if (Paths.Ffmpeg() == null)
				said.Add(await Updater.GetFfmpegAsync(new NowProgress(s => ShowHint(s))));
			ShowHint(string.Join("  ", said), Good);
		}
		catch (Exception ex) { ShowHint((said.Count > 0 ? string.Join("  ", said) + "  " : "") + "Failed: " + ex.Message, Bad); }
		finally { updateBtn.Enabled = true; RefreshUpdateButton(); }
	}

	// ---------- clipboard ----------

	static string? SafeClipboardText()
	{
		for (int i = 0; i < 5; i++)
		{
			try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
			catch { Thread.Sleep(40); }
		}
		return null;
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == Native.WM_CLIPBOARDUPDATE && settings.WatchClipboard)
		{
			var t = SafeClipboardText()?.Trim();
			if (IsUrl(t) && t != urlBox.Text.Trim())
			{
				urlBox.Text = t;
				ShowHint("Picked up the link you copied. Hit Yoink! when ready.", Good);
			}
		}
		base.WndProc(ref m);
	}

	// ---------- pipe (second launch / Chrome right-click) ----------

	void StartPipeServer()
	{
		listening = true;
		var t = new Thread(() =>
		{
			while (listening)
			{
				try
				{
					using var server = new NamedPipeServerStream(Program.PipeName, PipeDirection.In, 1);
					server.WaitForConnection();
					using var reader = new StreamReader(server, Encoding.UTF8);
					string line = reader.ReadLine() ?? "";
					var parts = line.Split('\t', 2);
					string mode = parts[0], url = parts.Length > 1 ? parts[1].Trim() : "";
					if (!IsDisposed) BeginInvoke(() => Incoming(url, mode));
				}
				catch { Thread.Sleep(200); }
			}
		}) { IsBackground = true, Name = "yoink-pipe" };
		t.Start();
	}

	void Incoming(string url, string mode)
	{
		if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
		Show();
		Activate();
		Native.FlashWindow(Handle, true);
		if (IsUrl(url)) AddJob(url, mode == "audio" ? "audio" : mode == "video" ? "video" : settings.Mode);
	}

	// ---------- Chrome hook ----------

	void ChromeSetup()
	{
		try
		{
			string manifest = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
			{
				["name"] = HostName,
				["description"] = "E-Dustries Yoink: receives links from the Send to Yoink extension",
				["path"] = Environment.ProcessPath!,
				["type"] = "stdio",
				["allowed_origins"] = new[] { $"chrome-extension://{ExtensionId}/" },
			}, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(Paths.HostManifest, manifest);
			using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Google\Chrome\NativeMessagingHosts\" + HostName))
				key.SetValue("", Paths.HostManifest);
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "Couldn't register with Chrome: " + ex.Message, "Yoink", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			return;
		}

		try { Clipboard.SetText("chrome://extensions"); } catch { }
		Shell("explorer.exe", $"\"{Paths.Extension}\"");
		MessageBox.Show(this,
			"Yoink is registered with Chrome (only the Send to Yoink extension can talk to it).\r\n\r\n" +
			"Now load the extension once:\r\n" +
			"  1. In Chrome, open chrome://extensions  (already on your clipboard)\r\n" +
			"  2. Turn on \"Developer mode\" (top right)\r\n" +
			"  3. Click \"Load unpacked\" and pick the folder that just opened:\r\n" +
			"     " + Paths.Extension + "\r\n\r\n" +
			"Then right-click any video page or link → Yoink video / Yoink audio only.\r\n" +
			"(The extension is ~25 lines in background.js. Read it, it does nothing else.)",
			"Chrome right-click setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
	}

	// ---------- closing ----------

	void OnClosing(object? sender, FormClosingEventArgs e)
	{
		var running = jobs.Where(j => j.State is JobState.Running or JobState.Queued).ToList();
		if (running.Count > 0 && e.CloseReason == CloseReason.UserClosing)
		{
			if (MessageBox.Show(this, $"{running.Count} download(s) still going. Quit and cancel them?", "Yoink",
					MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { e.Cancel = true; return; }
		}
		foreach (var j in running) j.Cancel();
		listening = false;
		Native.RemoveClipboardFormatListener(Handle);
	}
}

/// <summary>One download in the list: title, status, thin progress bar, buttons.</summary>
sealed class JobRow : Panel
{
	readonly Job job;
	readonly MainForm owner;
	readonly Label title = new(), status = new();
	readonly Panel bar = new();
	readonly Button primary, folder, remove;

	public JobRow(Job job, MainForm owner)
	{
		this.job = job;
		this.owner = owner;
		Height = 66;
		BackColor = MainForm.Panel2;
		Padding = new Padding(10, 6, 10, 6);

		title.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
		title.ForeColor = MainForm.Fg;
		title.AutoEllipsis = true;
		title.Location = new Point(10, 6);
		title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

		status.Font = new Font("Segoe UI", 9f);
		status.ForeColor = MainForm.Dim;
		status.AutoEllipsis = true;
		status.Location = new Point(10, 28);
		status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

		bar.Location = new Point(10, 52);
		bar.Height = 5;
		bar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		bar.BackColor = MainForm.BtnBg;
		bar.Paint += PaintBar;

		primary = MainForm.Btn("Cancel", false, 70, 28);
		folder = MainForm.Btn("Show", false, 58, 28);
		remove = MainForm.Btn("✕", false, 30, 28);
		foreach (var b in new[] { primary, folder, remove }) b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		primary.Click += (_, _) => OnPrimary();
		folder.Click += (_, _) =>
		{
			if (job.FilePath != null && File.Exists(job.FilePath)) MainForm.Shell("explorer.exe", $"/select,\"{job.FilePath}\"");
			else MainForm.Shell("explorer.exe", $"\"{job.Folder}\"");
		};
		remove.Click += (_, _) => { job.Cancel(); owner.RemoveRow(this, job); };

		Controls.AddRange(new Control[] { title, status, bar, primary, folder, remove });
		Layout += (_, _) => DoLayoutRow();
		Paint += (_, e) => { using var p = new Pen(MainForm.Bg); e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1); };
		Refresh();
	}

	void DoLayoutRow()
	{
		int right = ClientSize.Width - 10;
		remove.Location = new Point(right - remove.Width, 10);
		folder.Location = new Point(remove.Left - 6 - folder.Width, 10);
		primary.Location = new Point(folder.Left - 6 - primary.Width, 10);
		int textW = Math.Max(50, primary.Left - 18);
		title.Size = new Size(textW, 22);
		status.Size = new Size(textW, 20);
		bar.Width = ClientSize.Width - 20;
	}

	void PaintBar(object? s, PaintEventArgs e)
	{
		int w = (int)(bar.Width * Math.Clamp(job.Percent, 0, 100) / 100.0);
		Color c = job.State switch { JobState.Done => MainForm.Good, JobState.Failed => MainForm.Bad, _ => MainForm.Accent };
		using var br = new SolidBrush(c);
		e.Graphics.FillRectangle(br, 0, 0, job.State == JobState.Failed ? bar.Width : w, bar.Height);
	}

	void OnPrimary()
	{
		switch (job.State)
		{
			case JobState.Queued:
			case JobState.Running: job.Cancel(); break;
			case JobState.Done: if (job.FilePath != null) MainForm.Shell(job.FilePath); break;
			default: owner.Retry(this, job); break;
		}
	}

	public override void Refresh()
	{
		string icon = job.Mode == "audio" ? "🎵 " : "🎬 ";
		title.Text = icon + job.Title;
		status.Text = job.Status;
		status.ForeColor = job.State switch { JobState.Done => MainForm.Good, JobState.Failed => MainForm.Bad, _ => MainForm.Dim };
		primary.Text = job.State switch { JobState.Done => "▶ Play", JobState.Failed or JobState.Cancelled => "Retry", _ => "Cancel" };
		primary.BackColor = job.State == JobState.Done ? MainForm.Accent : MainForm.BtnBg;
		bar.Invalidate();
		base.Refresh();
	}
}
