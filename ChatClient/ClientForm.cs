using System.Net.Sockets;
using System.Text;
using ChatCommon;

namespace ChatClient;

/// <summary>İstemci arayüzü: bağlan, mesaj gönder, bağlantıyı kes, çevrimiçi kullanıcılar.</summary>
public class ClientForm : Form
{
    private readonly ChatClientService _client = new();
    private readonly List<string> _history = new();

    private TextBox txtHost, txtUsername, txtMessage;
    private NumericUpDown nudPort;
    private Button btnConnect, btnDisconnect, btnSend, btnSaveHistory;
    private Label lblStatus;
    private RichTextBox rtbMessages;
    private ListBox lstUsers;
    private CheckBox chkPrivate;

    public ClientForm()
    {
        BuildUi();
        _client.MessageReceived += (s, message) => RunOnUi(() => HandleMessage(message));
        _client.Disconnected += (s, reason) => RunOnUi(() =>
        {
            AppendLine($"[{DateTime.Now:HH:mm:ss}] *** {reason}", Color.Firebrick);
            lstUsers.Items.Clear();
            UpdateUi();
        });
        UpdateUi();
    }

    private void BuildUi()
    {
        Text = "Chat İstemcisi - YMH219";
        ClientSize = new Size(860, 580);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);

        var lblHost = new Label { Text = "Sunucu:", Location = new Point(12, 17), AutoSize = true };
        txtHost = new TextBox { Text = "127.0.0.1", Location = new Point(75, 14), Size = new Size(130, 25) };
        var lblPort = new Label { Text = "Port:", Location = new Point(215, 17), AutoSize = true };
        nudPort = new NumericUpDown { Location = new Point(255, 14), Size = new Size(80, 25), Minimum = 1024, Maximum = 65535, Value = 5000 };
        var lblUser = new Label { Text = "Kullanıcı adı:", Location = new Point(345, 17), AutoSize = true };
        txtUsername = new TextBox { Location = new Point(440, 14), Size = new Size(130, 25), MaxLength = 20 };
        btnConnect = new Button { Text = "Bağlan", Location = new Point(582, 10), Size = new Size(110, 34) };
        btnDisconnect = new Button { Text = "Bağlantıyı Kes", Location = new Point(698, 10), Size = new Size(150, 34) };
        btnConnect.Click += BtnConnect_Click;
        btnDisconnect.Click += async (s, e) => await _client.DisconnectAsync();

        lblStatus = new Label
        {
            Location = new Point(12, 52), Size = new Size(836, 28),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold), Padding = new Padding(8, 0, 0, 0)
        };

        rtbMessages = new RichTextBox { Location = new Point(12, 90), Size = new Size(626, 400), ReadOnly = true, BackColor = Color.White };

        var lblUsers = new Label { Text = "Çevrimiçi kullanıcılar:", Location = new Point(650, 90), AutoSize = true };
        lstUsers = new ListBox { Location = new Point(650, 114), Size = new Size(198, 320), IntegralHeight = false };
        chkPrivate = new CheckBox { Text = "Seçili kişiye özel gönder", Location = new Point(650, 442), AutoSize = true };

        txtMessage = new TextBox { Location = new Point(12, 502), Size = new Size(500, 27), MaxLength = 500 };
        txtMessage.KeyDown += TxtMessage_KeyDown;
        btnSend = new Button { Text = "Mesaj Gönder", Location = new Point(520, 498), Size = new Size(118, 34) };
        btnSend.Click += async (s, e) => await SendMessageAsync();
        btnSaveHistory = new Button { Text = "Geçmişi TXT Kaydet", Location = new Point(650, 498), Size = new Size(198, 34) };
        btnSaveHistory.Click += BtnSaveHistory_Click;

        var lblHint = new Label
        {
            Text = "İpucu: Enter ile gönder. Özel mesaj için sağdan kullanıcı seçip kutucuğu işaretleyin.",
            Location = new Point(12, 545), AutoSize = true, ForeColor = Color.DimGray
        };

        Controls.AddRange(new Control[] { lblHost, txtHost, lblPort, nudPort, lblUser, txtUsername, btnConnect, btnDisconnect,
                                          lblStatus, rtbMessages, lblUsers, lstUsers, chkPrivate,
                                          txtMessage, btnSend, btnSaveHistory, lblHint });
    }

    // ---------------- Bağlantı ----------------

    private async void BtnConnect_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtUsername.Text))
        {
            MessageBox.Show("Lütfen bir kullanıcı adı girin.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        btnConnect.Enabled = false;
        SetStatus("Bağlanılıyor...", Color.DarkOrange);
        try
        {
            await _client.ConnectAsync(txtHost.Text.Trim(), (int)nudPort.Value, txtUsername.Text);
            AppendLine($"[{DateTime.Now:HH:mm:ss}] *** {txtHost.Text}:{nudPort.Value} sunucusuna '{_client.Username}' olarak bağlandınız.", Color.SeaGreen);
            txtMessage.Focus();
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show("Bağlantı kurulamadı:\n" + ex.Message, "Bağlantı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UpdateUi();
        }
    }

    // ---------------- Mesajlaşma ----------------

    private async void TxtMessage_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;   // "ding" sesini engeller
            await SendMessageAsync();
        }
    }

    private async Task SendMessageAsync()
    {
        string text = txtMessage.Text.Trim();
        if (text.Length == 0 || !_client.IsConnected) return;

        try
        {
            if (chkPrivate.Checked)
            {
                if (lstUsers.SelectedItem == null)
                {
                    MessageBox.Show("Özel mesaj için sağdaki listeden bir kullanıcı seçin.", "Bilgi",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                await _client.SendPrivateAsync(lstUsers.SelectedItem.ToString(), text);
            }
            else
            {
                await _client.SendChatAsync(text);
            }
            txtMessage.Clear();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or SocketException)
        {
            MessageBox.Show("Mesaj gönderilemedi:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void HandleMessage(ChatMessage message)
    {
        switch (message.Type)
        {
            case MessageType.UserList:
                string selected = lstUsers.SelectedItem?.ToString();
                lstUsers.Items.Clear();
                foreach (string user in message.Users ?? new List<string>())
                {
                    lstUsers.Items.Add(user);
                }
                if (selected != null && lstUsers.Items.Contains(selected)) lstUsers.SelectedItem = selected;
                break;

            case MessageType.Chat:
                bool mine = string.Equals(message.Sender, _client.Username, StringComparison.OrdinalIgnoreCase);
                AppendLine(message.ToString(), mine ? Color.RoyalBlue : Color.Black);
                break;

            case MessageType.Private:
                AppendLine(message.ToString(), Color.DarkMagenta);
                break;

            case MessageType.System:
                AppendLine(message.ToString(), Color.Gray);
                break;

            case MessageType.Error:
                AppendLine(message.ToString(), Color.Firebrick);
                break;
        }
    }

    private void AppendLine(string line, Color color)
    {
        _history.Add(line);
        rtbMessages.SelectionStart = rtbMessages.TextLength;
        rtbMessages.SelectionColor = color;
        rtbMessages.AppendText(line + Environment.NewLine);
        rtbMessages.ScrollToCaret();
    }

    private void BtnSaveHistory_Click(object sender, EventArgs e)
    {
        if (_history.Count == 0)
        {
            MessageBox.Show("Kaydedilecek mesaj yok.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new SaveFileDialog { Filter = "Metin dosyası (*.txt)|*.txt", FileName = $"sohbet_gecmisi_{DateTime.Now:yyyyMMdd_HHmmss}.txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllLines(dialog.FileName, _history, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Dosya kaydedilemedi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ---------------- Arayüz durumu ----------------

    private void UpdateUi()
    {
        bool connected = _client.IsConnected;
        btnConnect.Enabled = !connected;
        btnDisconnect.Enabled = connected;
        txtHost.Enabled = nudPort.Enabled = txtUsername.Enabled = !connected;
        btnSend.Enabled = txtMessage.Enabled = connected;

        if (connected) SetStatus($"● Bağlı: {_client.Username}", Color.SeaGreen);
        else SetStatus("■ Bağlı değil", Color.DimGray);
    }

    private void SetStatus(string text, Color color)
    {
        lblStatus.Text = text;
        lblStatus.BackColor = color;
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
        await _client.DisconnectAsync();
    }
}
