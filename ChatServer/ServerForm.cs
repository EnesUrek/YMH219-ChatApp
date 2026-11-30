using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ChatServer;

/// <summary>Sunucu arayüzü: başlat/durdur, bağlı istemciler ve sunucu günlüğü.</summary>
public class ServerForm : Form
{
    private readonly ChatServerService _server = new();

    private NumericUpDown nudPort;
    private Button btnStart, btnStop, btnSaveLog;
    private Label lblStatus, lblAddresses, lblClientCount;
    private ListView lvClients;
    private ListBox lstLog;

    public ServerForm()
    {
        BuildUi();
        _server.LogMessage += (s, text) => RunOnUi(() => AddLog(text));
        _server.ClientsChanged += (s, e) => RunOnUi(RefreshClients);
        lblAddresses.Text = "Bu bilgisayarın IP adresleri: " + GetLocalAddresses();
        UpdateUi();
    }

    private void BuildUi()
    {
        Text = "Chat Sunucusu - YMH219";
        ClientSize = new Size(820, 560);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);

        var lblPort = new Label { Text = "Port:", Location = new Point(12, 17), AutoSize = true };
        nudPort = new NumericUpDown { Location = new Point(60, 14), Size = new Size(90, 25), Minimum = 1024, Maximum = 65535, Value = 5000 };
        btnStart = new Button { Text = "Sunucuyu Başlat", Location = new Point(165, 10), Size = new Size(150, 34) };
        btnStop = new Button { Text = "Sunucuyu Durdur", Location = new Point(325, 10), Size = new Size(150, 34) };
        lblStatus = new Label
        {
            Location = new Point(490, 10), Size = new Size(318, 34),
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };
        lblAddresses = new Label { Location = new Point(12, 52), Size = new Size(796, 22), ForeColor = Color.DimGray, AutoEllipsis = true };

        btnStart.Click += BtnStart_Click;
        btnStop.Click += async (s, e) =>
        {
            await _server.StopAsync();
            UpdateUi();
        };

        lblClientCount = new Label { Location = new Point(12, 82), Size = new Size(796, 22), Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        lvClients = new ListView
        {
            Location = new Point(12, 106), Size = new Size(796, 150),
            View = View.Details, FullRowSelect = true, GridLines = true
        };
        lvClients.Columns.Add("Kullanıcı Adı", 220);
        lvClients.Columns.Add("IP : Port", 260);
        lvClients.Columns.Add("Bağlanma Zamanı", 290);

        var lblLog = new Label { Text = "Sunucu Günlüğü (mesajlar ve olaylar):", Location = new Point(12, 266), AutoSize = true, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        lstLog = new ListBox { Location = new Point(12, 290), Size = new Size(796, 215), HorizontalScrollbar = true, IntegralHeight = false };
        btnSaveLog = new Button { Text = "Günlüğü TXT Kaydet", Location = new Point(12, 514), Size = new Size(180, 34) };
        btnSaveLog.Click += BtnSaveLog_Click;

        Controls.AddRange(new Control[] { lblPort, nudPort, btnStart, btnStop, lblStatus, lblAddresses,
                                          lblClientCount, lvClients, lblLog, lstLog, btnSaveLog });
    }

    private void BtnStart_Click(object sender, EventArgs e)
    {
        try
        {
            _server.Start((int)nudPort.Value);
        }
        catch (SocketException ex)
        {
            MessageBox.Show($"Sunucu başlatılamadı. Port kullanımda olabilir.\n\n{ex.Message}", "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        UpdateUi();
    }

    private void RefreshClients()
    {
        lvClients.BeginUpdate();
        lvClients.Items.Clear();
        foreach (var client in _server.Clients)
        {
            var item = new ListViewItem(client.Username);
            item.SubItems.Add(client.RemoteEndPoint);
            item.SubItems.Add(client.ConnectedAt.ToString("dd.MM.yyyy HH:mm:ss"));
            lvClients.Items.Add(item);
        }
        lvClients.EndUpdate();
        lblClientCount.Text = $"Bağlı istemciler: {_server.Clients.Count}";
    }

    private void AddLog(string text)
    {
        lstLog.Items.Add(text);
        lstLog.TopIndex = Math.Max(0, lstLog.Items.Count - 1);
    }

    private void UpdateUi()
    {
        btnStart.Enabled = !_server.IsRunning;
        btnStop.Enabled = _server.IsRunning;
        nudPort.Enabled = !_server.IsRunning;
        lblStatus.Text = _server.IsRunning ? $"● ÇALIŞIYOR (port {_server.Port})" : "■ DURDURULDU";
        lblStatus.BackColor = _server.IsRunning ? Color.SeaGreen : Color.DimGray;
        RefreshClients();
    }

    private void BtnSaveLog_Click(object sender, EventArgs e)
    {
        if (lstLog.Items.Count == 0)
        {
            MessageBox.Show("Kaydedilecek günlük kaydı yok.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new SaveFileDialog { Filter = "Metin dosyası (*.txt)|*.txt", FileName = $"sunucu_gunlugu_{DateTime.Now:yyyyMMdd_HHmmss}.txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllLines(dialog.FileName, lstLog.Items.Cast<object>().Select(o => o.ToString()), Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Dosya kaydedilemedi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string GetLocalAddresses()
    {
        try
        {
            var addresses = Dns.GetHostAddresses(Dns.GetHostName())
                               .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                               .Select(a => a.ToString());
            return "127.0.0.1, " + string.Join(", ", addresses);
        }
        catch (SocketException)
        {
            return "127.0.0.1";
        }
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_server.IsRunning)
        {
            await _server.StopAsync();
        }
    }
}
