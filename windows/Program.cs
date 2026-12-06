using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Elektroschema
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class MainForm : Form
    {
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        readonly string settingsFile;

        public MainForm()
        {
            Text = "Електросхема";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1400, 900);
            MinimumSize = new Size(700, 500);
            var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Elektroschema");
            Directory.CreateDirectory(dataDir);
            settingsFile = Path.Combine(dataDir, "window.txt");
            RestoreWindow();
            Controls.Add(web);
            Load += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(dataDir, "WebView2"));
                    await web.EnsureCoreWebView2Async(env);
                }
                catch (Exception)
                {
                    MessageBox.Show("Для роботи потрібен компонент Microsoft Edge WebView2 Runtime.\nВстановіть його з https://go.microsoft.com/fwlink/p/?LinkId=2124703 і запустіть програму знову.",
                        "Електросхема", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                    return;
                }
                var core = web.CoreWebView2;
                var webDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
                core.SetVirtualHostNameToFolderMapping("elektroschema.local", webDir, CoreWebView2HostResourceAccessKind.Allow);
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.WebMessageReceived += OnMessage;
                core.NewWindowRequested += (o, a) =>
                {
                    a.Handled = true;
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(a.Uri) { UseShellExecute = true }); } catch { }
                };
                core.Navigate("https://elektroschema.local/index.html");
            };
            FormClosing += (s, e) => SaveWindow();
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string json = e.WebMessageAsJson;
            string name = Field(json, "name"), b64 = Field(json, "b64");
            if (Field(json, "type") != "save" || name == null || b64 == null) return;
            var ext = Path.GetExtension(name);
            using (var dlg = new SaveFileDialog
            {
                FileName = name,
                Filter = (ext.Length > 1 ? $"*{ext}|*{ext}|" : "") + "Усі файли|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) { Toast("Збереження скасовано"); return; }
                try
                {
                    File.WriteAllBytes(dlg.FileName, Convert.FromBase64String(b64));
                    Toast("Збережено: " + dlg.FileName);
                }
                catch (Exception ex) { MessageBox.Show("Не вдалося зберегти файл:\n" + ex.Message, "Електросхема"); }
            }
        }

        void Toast(string msg)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in msg)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 32) sb.Append(' ');
                else sb.Append(c);
            }
            sb.Append('"');
            _ = web.CoreWebView2?.ExecuteScriptAsync("window.esToast&&esToast(" + sb + ")");
        }

        // Мінімальний розбір рядкового поля з JSON-повідомлення сторінки
        static string Field(string json, string key)
        {
            var k = "\"" + key + "\":";
            int i = json.IndexOf(k, StringComparison.Ordinal);
            if (i < 0) return null;
            i += k.Length;
            while (i < json.Length && json[i] == ' ') i++;
            if (i >= json.Length || json[i] != '"') return null;
            var sb = new StringBuilder();
            for (i++; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i + 1 < json.Length)
                {
                    char n = json[++i];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 < json.Length) { sb.Append((char)Convert.ToInt32(json.Substring(i + 1, 4), 16)); i += 4; }
                            break;
                        default: sb.Append(n); break;
                    }
                }
                else sb.Append(c);
            }
            return null;
        }

        void RestoreWindow()
        {
            try
            {
                var p = File.ReadAllText(settingsFile).Split(';');
                var r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                if (Screen.AllScreens is var scr && Array.Exists(scr, s => s.WorkingArea.IntersectsWith(r)))
                {
                    StartPosition = FormStartPosition.Manual;
                    Bounds = r;
                }
                if (p.Length > 4 && p[4] == "max") WindowState = FormWindowState.Maximized;
            }
            catch { }
        }

        void SaveWindow()
        {
            try
            {
                var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                File.WriteAllText(settingsFile, $"{r.X};{r.Y};{r.Width};{r.Height};{(WindowState == FormWindowState.Maximized ? "max" : "")}");
            }
            catch { }
        }
    }
}
