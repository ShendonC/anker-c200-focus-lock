using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AnkerC200FocusLock
{
    public sealed class MainForm : Form
    {
        private readonly AppConfig _config;
        private readonly ComboBox _cmbDevices;
        private readonly Button _btnRefresh;
        private readonly Label _lblStatusDot;
        private readonly Label _lblStatusText;
        private readonly Label _lblHardwareInfo;
        private readonly Button _btnLockToggle;
        private readonly Button _btnCaptureAf;
        private readonly TrackBar _trackFocus;
        private readonly Label _lblFocusVal;
        private readonly Label _lblRangeHint;
        private readonly CheckBox _chkGuard;
        private readonly CheckBox _chkStartup;
        private readonly Button _btnOpenCamera;
        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _trayToggleItem;
        private readonly System.Windows.Forms.Timer _guardTimer;
        private readonly Icon _iconLocked;
        private readonly Icon _iconAuto;
        private readonly Icon _iconError;

        private FocusRange _currentRange;
        private bool _updatingUi;
        private bool _forceExit;
        private int _reapplyCount;
        private DateTime _lastSliderApply = DateTime.MinValue;

        private static readonly Color BgDark = Color.FromArgb(20, 22, 28);
        private static readonly Color PanelDark = Color.FromArgb(30, 34, 44);
        private static readonly Color BorderSubtle = Color.FromArgb(52, 58, 74);
        private static readonly Color TextPrimary = Color.FromArgb(240, 243, 248);
        private static readonly Color TextMuted = Color.FromArgb(156, 166, 186);
        private static readonly Color AccentLocked = Color.FromArgb(46, 184, 114);
        private static readonly Color AccentAuto = Color.FromArgb(234, 154, 46);
        private static readonly Color AccentBlue = Color.FromArgb(68, 132, 245);
        private static readonly Color AccentError = Color.FromArgb(224, 82, 92);

        public MainForm(bool startMinimized)
        {
            _config = AppConfig.Load();

            Text = "Anker C200 Focus Lock";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 408);
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);
            _iconLocked = CreateAppIcon(AccentLocked);
            _iconAuto = CreateAppIcon(AccentAuto);
            _iconError = CreateAppIcon(AccentError);
            Icon = _iconLocked;

            // Header / Device Row
            var lblDev = new Label
            {
                Text = "CÂMERA UVC",
                Location = new Point(20, 16),
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            };

            _cmbDevices = new ComboBox
            {
                Location = new Point(20, 35),
                Width = 312,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = PanelDark,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            _cmbDevices.SelectedIndexChanged += (s, e) => OnDeviceSelected();

            _btnRefresh = CreateButton("Atualizar", new Point(340, 34), new Size(80, 27), PanelDark);
            _btnRefresh.Click += (s, e) => RefreshDevices();

            // Status Card
            var statusCard = new Panel
            {
                Location = new Point(20, 74),
                Size = new Size(400, 62),
                BackColor = PanelDark
            };
            statusCard.Paint += DrawCardBorder;

            _lblStatusDot = new Label
            {
                Text = "●",
                Location = new Point(14, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = AccentAuto
            };

            _lblStatusText = new Label
            {
                Text = "Verificando câmera...",
                Location = new Point(36, 12),
                Size = new Size(350, 22),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = TextPrimary
            };

            _lblHardwareInfo = new Label
            {
                Text = "Aguardando leitura UVC...",
                Location = new Point(36, 36),
                Size = new Size(350, 18),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted
            };

            statusCard.Controls.Add(_lblStatusDot);
            statusCard.Controls.Add(_lblStatusText);
            statusCard.Controls.Add(_lblHardwareInfo);

            // Main Action Buttons
            _btnLockToggle = CreateButton("TRAVAR FOCO MANUAL", new Point(20, 148), new Size(216, 40), AccentLocked);
            _btnLockToggle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnLockToggle.Click += (s, e) => ToggleFocusLock();

            _btnCaptureAf = CreateButton("Capturar AF e Travar", new Point(246, 148), new Size(174, 40), AccentBlue);
            _btnCaptureAf.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnCaptureAf.Click += (s, e) => CaptureCurrentAfAndLock();

            // Focus Slider Card
            var sliderCard = new Panel
            {
                Location = new Point(20, 200),
                Size = new Size(400, 108),
                BackColor = PanelDark
            };
            sliderCard.Paint += DrawCardBorder;

            var lblSliderTitle = new Label
            {
                Text = "DISTÂNCIA DO FOCO MANUAL",
                Location = new Point(14, 10),
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            };

            _lblFocusVal = new Label
            {
                Text = _config.FocusValue.ToString(),
                Location = new Point(320, 8),
                Size = new Size(66, 22),
                TextAlign = ContentAlignment.TopRight,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold)
            };

            _trackFocus = new TrackBar
            {
                Location = new Point(10, 32),
                Size = new Size(380, 36),
                Minimum = 300,
                Maximum = 650,
                TickFrequency = 25,
                SmallChange = 1,
                LargeChange = 10,
                Value = Clamp(_config.FocusValue, 300, 650),
                BackColor = PanelDark
            };
            _trackFocus.Scroll += OnSliderScroll;
            _trackFocus.MouseUp += (s, e) => ApplyFocusFromSlider(forceSave: true);

            _lblRangeHint = new Label
            {
                Text = "300 (longe)  —  650 (perto)",
                Location = new Point(14, 74),
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8f)
            };

            var btnM5 = CreateButton("-5", new Point(214, 70), new Size(38, 25), BgDark);
            var btnM1 = CreateButton("-1", new Point(256, 70), new Size(38, 25), BgDark);
            var btnP1 = CreateButton("+1", new Point(298, 70), new Size(38, 25), BgDark);
            var btnP5 = CreateButton("+5", new Point(340, 70), new Size(42, 25), BgDark);
            btnM5.Click += (s, e) => NudgeFocus(-5);
            btnM1.Click += (s, e) => NudgeFocus(-1);
            btnP1.Click += (s, e) => NudgeFocus(1);
            btnP5.Click += (s, e) => NudgeFocus(5);

            sliderCard.Controls.Add(lblSliderTitle);
            sliderCard.Controls.Add(_lblFocusVal);
            sliderCard.Controls.Add(_trackFocus);
            sliderCard.Controls.Add(_lblRangeHint);
            sliderCard.Controls.Add(btnM5);
            sliderCard.Controls.Add(btnM1);
            sliderCard.Controls.Add(btnP1);
            sliderCard.Controls.Add(btnP5);

            // Options & Footer
            _chkGuard = new CheckBox
            {
                Text = "Guardião contínuo (reaplica se Meet/Teams/Discord resetar o foco)",
                Location = new Point(22, 320),
                AutoSize = true,
                Checked = _config.GuardEnabled,
                ForeColor = TextPrimary
            };
            _chkGuard.CheckedChanged += (s, e) =>
            {
                _config.GuardEnabled = _chkGuard.Checked;
                _config.Save();
            };

            _chkStartup = new CheckBox
            {
                Text = "Iniciar minimizado com o Windows",
                Location = new Point(22, 344),
                AutoSize = true,
                Checked = AppConfig.IsStartupEnabled(),
                ForeColor = TextPrimary
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                AppConfig.SetStartupEnabled(_chkStartup.Checked, Application.ExecutablePath);
            };

            _btnOpenCamera = CreateButton("Abrir Câmera do Windows (Preview)", new Point(20, 370), new Size(255, 28), PanelDark);
            _btnOpenCamera.Click += (s, e) => OpenWindowsCamera();

            var btnHideTray = CreateButton("Minimizar p/ Bandeja", new Point(285, 370), new Size(135, 28), PanelDark);
            btnHideTray.Click += (s, e) => HideToTray();

            Controls.Add(lblDev);
            Controls.Add(_cmbDevices);
            Controls.Add(_btnRefresh);
            Controls.Add(statusCard);
            Controls.Add(_btnLockToggle);
            Controls.Add(_btnCaptureAf);
            Controls.Add(sliderCard);
            Controls.Add(_chkGuard);
            Controls.Add(_chkStartup);
            Controls.Add(_btnOpenCamera);
            Controls.Add(btnHideTray);

            // System Tray
            var trayMenu = new ContextMenuStrip();
            var trayOpen = new ToolStripMenuItem("Abrir janela", null, (s, e) => RestoreFromTray());
            _trayToggleItem = new ToolStripMenuItem("Travar foco manual", null, (s, e) => ToggleFocusLock());
            var trayExit = new ToolStripMenuItem("Sair", null, (s, e) => ExitApplication());
            trayMenu.Items.Add(trayOpen);
            trayMenu.Items.Add(_trayToggleItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(trayExit);

            _trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "Anker C200 Focus Lock",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();

            // Guard Timer (checks every 1.5s)
            _guardTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            _guardTimer.Tick += (s, e) => OnGuardTick();

            RefreshDevices();

            if (_config.IsFirstRun)
            {
                var initial = DirectShowCamera.GetFocusState(ActiveDeviceName, ActiveDevicePath);
                if (initial.Connected)
                {
                    int seeded = Clamp(initial.Value, _trackFocus.Minimum, _trackFocus.Maximum);
                    _config.FocusValue = seeded;
                    _updatingUi = true;
                    _trackFocus.Value = seeded;
                    _lblFocusVal.Text = seeded.ToString();
                    _updatingUi = false;
                }
            }

            if (_config.FocusLocked)
                ApplyLockedFocus(_config.FocusValue, save: _config.IsFirstRun);
            else
                PollHardwareStatus();

            _guardTimer.Start();

            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Opacity = 0;
                Shown += (s, e) =>
                {
                    Hide();
                    Opacity = 1;
                };
            }
        }

        private Button CreateButton(string text, Point loc, Size size, Color bg)
        {
            var btn = new Button
            {
                Text = text,
                Location = loc,
                Size = size,
                BackColor = bg,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = BorderSubtle;
            btn.FlatAppearance.BorderSize = 1;
            return btn;
        }

        private void DrawCardBorder(object sender, PaintEventArgs e)
        {
            var p = (Panel)sender;
            using (var pen = new Pen(BorderSubtle, 1))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            }
        }

        private void RefreshDevices()
        {
            _updatingUi = true;
            try
            {
                var devices = DirectShowCamera.ListDevices();
                _cmbDevices.Items.Clear();
                foreach (var d in devices)
                    _cmbDevices.Items.Add(d);

                int bestIdx = -1;
                for (int i = 0; i < devices.Count; i++)
                {
                    if (!string.IsNullOrEmpty(_config.DevicePath) &&
                        string.Equals(devices[i].DevicePath, _config.DevicePath, StringComparison.OrdinalIgnoreCase))
                    {
                        bestIdx = i;
                        break;
                    }
                    if (devices[i].FriendlyName.IndexOf("C200", StringComparison.OrdinalIgnoreCase) >= 0)
                        bestIdx = i;
                }
                if (bestIdx < 0 && devices.Count > 0)
                    bestIdx = 0;

                if (bestIdx >= 0)
                    _cmbDevices.SelectedIndex = bestIdx;
            }
            finally
            {
                _updatingUi = false;
            }
            OnDeviceSelected();
        }

        private CameraDeviceInfo SelectedDevice
        {
            get { return _cmbDevices.SelectedItem as CameraDeviceInfo; }
        }

        private string ActiveDeviceName
        {
            get { return SelectedDevice != null ? SelectedDevice.FriendlyName : _config.DeviceName; }
        }

        private string ActiveDevicePath
        {
            get { return SelectedDevice != null ? SelectedDevice.DevicePath : _config.DevicePath; }
        }

        private void OnDeviceSelected()
        {
            if (_updatingUi) return;

            var dev = SelectedDevice;
            if (dev != null)
            {
                _config.DeviceName = dev.FriendlyName;
                _config.DevicePath = dev.DevicePath;
                _config.Save();
            }

            _currentRange = DirectShowCamera.GetFocusRange(ActiveDeviceName, ActiveDevicePath);
            if (_currentRange != null)
            {
                _updatingUi = true;
                _trackFocus.Minimum = _currentRange.Min;
                _trackFocus.Maximum = _currentRange.Max;
                _trackFocus.SmallChange = _currentRange.Step;
                _trackFocus.LargeChange = Math.Max(_currentRange.Step * 5, (_currentRange.Max - _currentRange.Min) / 20);
                _trackFocus.TickFrequency = Math.Max(1, (_currentRange.Max - _currentRange.Min) / 14);
                _config.FocusValue = Clamp(_config.FocusValue, _currentRange.Min, _currentRange.Max);
                _trackFocus.Value = _config.FocusValue;
                _lblFocusVal.Text = _config.FocusValue.ToString();
                _lblRangeHint.Text = string.Format("{0} (mais longe)  —  {1} (mais perto)", _currentRange.Min, _currentRange.Max);
                _updatingUi = false;
            }

            PollHardwareStatus();
        }

        private void OnSliderScroll(object sender, EventArgs e)
        {
            if (_updatingUi) return;
            _lblFocusVal.Text = _trackFocus.Value.ToString();
            if ((DateTime.UtcNow - _lastSliderApply).TotalMilliseconds >= 35)
            {
                _lastSliderApply = DateTime.UtcNow;
                ApplyFocusFromSlider(forceSave: false);
            }
        }

        private void ApplyFocusFromSlider(bool forceSave)
        {
            int val = _trackFocus.Value;
            _config.FocusValue = val;
            _config.FocusLocked = true;
            ApplyLockedFocus(val, save: forceSave);
        }

        private void NudgeFocus(int delta)
        {
            int next = Clamp(_trackFocus.Value + delta, _trackFocus.Minimum, _trackFocus.Maximum);
            _trackFocus.Value = next;
            _lblFocusVal.Text = next.ToString();
            ApplyFocusFromSlider(forceSave: true);
        }

        private void ToggleFocusLock()
        {
            if (_config.FocusLocked)
            {
                _config.FocusLocked = false;
                _config.Save();
                string err;
                DirectShowCamera.SetFocus(ActiveDeviceName, ActiveDevicePath, _config.FocusValue, false, out err);
                PollHardwareStatus();
            }
            else
            {
                _config.FocusLocked = true;
                ApplyLockedFocus(_trackFocus.Value, save: true);
            }
        }

        private void CaptureCurrentAfAndLock()
        {
            string err;
            var state = DirectShowCamera.GetFocusState(ActiveDeviceName, ActiveDevicePath);
            if (!state.Connected)
            {
                UpdateStatusUi(false, false, 0, state.Error);
                return;
            }

            if (!state.IsAuto)
            {
                DirectShowCamera.SetFocus(ActiveDeviceName, ActiveDevicePath, state.Value, false, out err);
                Thread.Sleep(600);
                state = DirectShowCamera.GetFocusState(ActiveDeviceName, ActiveDevicePath);
            }

            if (state.Connected)
            {
                int captured = Clamp(state.Value, _trackFocus.Minimum, _trackFocus.Maximum);
                _updatingUi = true;
                _trackFocus.Value = captured;
                _lblFocusVal.Text = captured.ToString();
                _updatingUi = false;

                _config.FocusValue = captured;
                _config.FocusLocked = true;
                ApplyLockedFocus(captured, save: true);
            }
        }

        private void ApplyLockedFocus(int value, bool save)
        {
            if (save) _config.Save();

            string err;
            bool ok = DirectShowCamera.SetFocus(ActiveDeviceName, ActiveDevicePath, value, true, out err);
            if (ok)
            {
                UpdateStatusUi(true, true, value, null);
            }
            else
            {
                UpdateStatusUi(false, true, value, err);
            }
        }

        private void OnGuardTick()
        {
            var state = DirectShowCamera.GetFocusState(ActiveDeviceName, ActiveDevicePath);
            if (!state.Connected)
            {
                UpdateStatusUi(false, _config.FocusLocked, _config.FocusValue, state.Error);
                return;
            }

            if (_config.FocusLocked && _config.GuardEnabled)
            {
                if (state.IsAuto || state.Value != _config.FocusValue)
                {
                    string err;
                    if (DirectShowCamera.SetFocus(ActiveDeviceName, ActiveDevicePath, _config.FocusValue, true, out err))
                    {
                        _reapplyCount++;
                        UpdateStatusUi(true, true, _config.FocusValue, null);
                        return;
                    }
                }
            }

            if (!_config.FocusLocked)
            {
                _updatingUi = true;
                int clamped = Clamp(state.Value, _trackFocus.Minimum, _trackFocus.Maximum);
                _trackFocus.Value = clamped;
                _lblFocusVal.Text = state.Value.ToString();
                _updatingUi = false;
            }

            UpdateStatusUi(true, !state.IsAuto, state.Value, null);
        }

        private void PollHardwareStatus()
        {
            var state = DirectShowCamera.GetFocusState(ActiveDeviceName, ActiveDevicePath);
            if (!state.Connected)
            {
                UpdateStatusUi(false, _config.FocusLocked, _config.FocusValue, state.Error);
                return;
            }
            UpdateStatusUi(true, !state.IsAuto, state.Value, null);
        }

        private void UpdateStatusUi(bool connected, bool isManual, int hwValue, string error)
        {
            if (!connected)
            {
                _lblStatusDot.ForeColor = AccentError;
                _lblStatusText.Text = "Câmera desconectada ou ocupada";
                _lblHardwareInfo.Text = error ?? "Reconecte a Anker PowerConf C200";
                _trayIcon.Text = "Anker C200 Focus Lock — Desconectada";
                _trayIcon.Icon = _iconError;
                UpdateLockButtonStyle();
                return;
            }

            if (isManual)
            {
                _lblStatusDot.ForeColor = AccentLocked;
                _lblStatusText.Text = string.Format("Foco TRAVADO em {0} (Manual)", hwValue);
                _lblHardwareInfo.Text = _reapplyCount > 0
                    ? string.Format("Autofoco bloqueado • Guardião corrigiu {0}x", _reapplyCount)
                    : "Autofoco desativado via hardware UVC";
                _trayIcon.Text = string.Format("Anker C200 — Travado em {0}", hwValue);
                _trayIcon.Icon = _iconLocked;
            }
            else
            {
                _lblStatusDot.ForeColor = AccentAuto;
                _lblStatusText.Text = string.Format("Autofoco ATIVO (lente em {0})", hwValue);
                _lblHardwareInfo.Text = "Clique em 'Travar Foco Manual' para congelar a lente";
                _trayIcon.Text = string.Format("Anker C200 — Autofoco ({0})", hwValue);
                _trayIcon.Icon = _iconAuto;
            }

            UpdateLockButtonStyle();
        }

        private void UpdateLockButtonStyle()
        {
            if (_config.FocusLocked)
            {
                _btnLockToggle.Text = "DESTRAVAR (VOLTAR P/ AUTO)";
                _btnLockToggle.BackColor = Color.FromArgb(46, 134, 90);
                _trayToggleItem.Text = "Destravar foco (Auto)";
            }
            else
            {
                _btnLockToggle.Text = "TRAVAR FOCO MANUAL";
                _btnLockToggle.BackColor = AccentAuto;
                _trayToggleItem.Text = "Travar foco manual";
            }
        }

        private void OpenWindowsCamera()
        {
            try
            {
                Process.Start(new ProcessStartInfo("microsoft.windows.camera:") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível abrir a Câmera do Windows: " + ex.Message,
                    "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void HideToTray()
        {
            ShowInTaskbar = false;
            Hide();
        }

        public void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            Activate();
        }

        private void ExitApplication()
        {
            _forceExit = true;
            _guardTimer.Stop();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _iconLocked.Dispose();
            _iconAuto.Dispose();
            _iconError.Dispose();
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            _guardTimer.Stop();
            _trayIcon.Visible = false;
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.WM_SHOWME)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static Icon CreateAppIcon(Color accent)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var bg = new SolidBrush(Color.FromArgb(24, 28, 38)))
                using (var ring = new Pen(accent, 3f))
                using (var core = new SolidBrush(accent))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                    g.DrawEllipse(ring, 4, 4, 24, 24);
                    g.FillEllipse(core, 11, 11, 10, 10);
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
