using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OnyxChanger.Core;
using OnyxChanger.Services;

namespace OnyxChanger;

public partial class MainWindow : Window
{
    private readonly IdentityService _service = new();
    private IdentitySnapshot? _current;
    private string? _newHwid;
    private bool _busy;
    private bool _isAdmin;

    private Brush Positive => (Brush)FindResource("PositiveBrush");
    private Brush Warning => (Brush)FindResource("WarningBrush");
    private Brush Critical => (Brush)FindResource("CriticalBrush");
    private Brush Muted => (Brush)FindResource("TextMutedBrush");

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    // ---------------- Startup ----------------

    private async Task InitializeAsync()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        _isAdmin = SystemIdentity.IsAdministrator();
        BarRight.Text = $"{(_isAdmin ? "Administrator" : "Standard user")}   /   v{version}";

        SetState("Detecting identifiers", Muted, busy: true);
        try
        {
            var adapters = await Task.Run(NetworkAdapters.List);
            AdapterCombo.ItemsSource = adapters;
            AdapterCombo.SelectedIndex = adapters.Count > 0 ? 0 : -1;
            if (adapters.Count == 0) { MacCheck.IsChecked = false; MacCheck.IsEnabled = false; }

            await RefreshAsync();
            ShowLastChange();

            if (_isAdmin) SetState("Ready", Positive, busy: false);
            else SetState("Read only: restart as administrator to change IDs", Warning, busy: false, allowChange: false);
            OperationText.Text = SystemIdentity.RenamePending() ? "Restart pending for new computer name" : "Idle";
        }
        catch (Exception ex)
        {
            SetState("Could not read identifiers", Critical, busy: false, allowChange: false);
            OperationText.Text = ex.Message;
        }
    }

    private AdapterInfo? SelectedAdapter => AdapterCombo.SelectedItem as AdapterInfo;

    private async Task RefreshAsync()
    {
        var adapter = SelectedAdapter;
        _current = await Task.Run(() => _service.Read(adapter));
        CurrentHwidBox.Text = _current.Hwid;
        MacValue.Text = _current.MacAddress.Length > 0 ? IdentifierValidator.FormatMac(_current.MacAddress) : "—";
        NameValue.Text = SystemIdentity.RenamePending() ? $"{_current.ComputerName}  (after restart)" : _current.ComputerName;
        AdValue.Text = _current.AdvertisingId.Length > 0 ? Shorten(_current.AdvertisingId) : "Not set";
        AdValue.ToolTip = _current.AdvertisingId.Length > 0 ? _current.AdvertisingId : null;
        HardwareValue.Text = _current.HardwareId;
        RestoreButton.IsEnabled = _isAdmin && !_service.Backup.IsEmpty;
    }

    private static string Shorten(string id) => id.Length > 18 ? id[..8] + "…" + id[^8..] : id;

    private void ShowLastChange() =>
        LastChangeText.Text = _service.Backup.LastChange is { } t ? t.LocalDateTime.ToString("yyyy-MM-dd  HH:mm:ss") : "Never";

    // ---------------- Actions ----------------

    private async void Change_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var options = new ChangeOptions(SelectedAdapter, MacCheck.IsChecked == true, NameCheck.IsChecked == true, AdCheck.IsChecked == true);
        if (!options.Mac && !options.ComputerName && !options.AdvertisingId)
        {
            ShowToast("Tick at least one identifier to change.", Warning);
            return;
        }

        SetState("Working", Warning, busy: true);
        ChangeButtonText.Text = "CHANGING…";
        OperationText.Text = options.Mac ? "Changing MAC address (network drops for a few seconds)" : "Changing identifiers";

        try
        {
            var result = await _service.ChangeAsync(options);
            await RefreshAsync();

            if (result.Changed.Count > 0)
            {
                _newHwid = result.Snapshot.Hwid;
                NewHwidBox.Text = _newHwid;
                CopyNewButton.IsEnabled = true;
                NewHwidHint.Text = "Changed: " + string.Join(", ", result.Changed) + ".";
                ShowLastChange();
                FlashField(NewHwidBox);
            }

            OperationText.Text = result.RebootNeeded ? "Restart Windows to apply the new computer name" : "Done";
            if (result.Failed.Count == 0)
                ShowToast(result.RebootNeeded ? "HWID changed. Restart to finish applying the computer name." : "HWID changed successfully.", Positive);
            else if (result.Changed.Count > 0)
                ShowToast("Partly changed. " + string.Join(" ", result.Failed), Warning, seconds: 6);
            else
                ShowToast("Nothing changed. " + string.Join(" ", result.Failed), Critical, seconds: 6);
        }
        catch (Exception ex)
        {
            OperationText.Text = "Failed";
            ShowToast(ex.Message, Critical, seconds: 6);
        }
        finally
        {
            ChangeButtonText.Text = "CHANGE HWID";
            SetState("Ready", Positive, busy: false);
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetState("Restoring", Warning, busy: true);
        OperationText.Text = "Restoring original identifiers";
        try
        {
            var failed = await _service.RestoreAsync();
            await RefreshAsync();
            ShowLastChange();
            NewHwidBox.Text = "—";
            CopyNewButton.IsEnabled = false;
            NewHwidHint.Text = "Appears here after you change your HWID.";
            OperationText.Text = SystemIdentity.RenamePending() ? "Restart Windows to apply the original computer name" : "Restored";
            if (failed.Count == 0) ShowToast("Original identifiers restored.", Positive);
            else ShowToast("Some values could not be restored. " + string.Join(" ", failed), Critical, seconds: 6);
        }
        catch (Exception ex)
        {
            OperationText.Text = "Restore failed";
            ShowToast(ex.Message, Critical, seconds: 6);
        }
        finally
        {
            SetState("Ready", Positive, busy: false);
        }
    }

    private async void AdapterCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_busy && _current is not null) await RefreshAsync();
    }

    private void CopyCurrent_Click(object sender, RoutedEventArgs e) => Copy(CurrentHwidBox.Text);
    private void CopyNew_Click(object sender, RoutedEventArgs e) { if (_newHwid is not null) Copy(_newHwid); }

    private void Copy(string text)
    {
        try
        {
            Clipboard.SetText(text);
            ShowToast("Copied to clipboard.", Positive, seconds: 1.6);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            ShowToast("Clipboard is busy, try again.", Warning);
        }
    }

    // ---------------- UI helpers ----------------

    private void SetState(string text, Brush dot, bool busy, bool allowChange = true)
    {
        _busy = busy;
        ReadyText.Text = BarText.Text = text;
        ReadyDot.Fill = BarDot.Fill = dot;
        var canChange = !busy && allowChange && _isAdmin;
        ChangeButton.IsEnabled = canChange;
        MacCheck.IsEnabled = canChange && AdapterCombo.Items.Count > 0;
        NameCheck.IsEnabled = AdCheck.IsEnabled = AdapterCombo.IsEnabled = canChange;
        RestoreButton.IsEnabled = canChange && !_service.Backup.IsEmpty;
    }

    private void ShowToast(string message, Brush dot, double seconds = 3)
    {
        ToastText.Text = message;
        ToastDot.Fill = dot;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180)), ease));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(seconds))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(seconds + 0.3))));
        Toast.BeginAnimation(OpacityProperty, fade);

        var slide = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
        ToastShift.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    private static void FlashField(UIElement element)
    {
        var pulse = new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(450)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        element.BeginAnimation(OpacityProperty, pulse);
    }

    // ---------------- Window chrome ----------------

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
