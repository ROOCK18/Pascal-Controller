// Pages/MainPage.xaml.cs
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using System;
using System.Collections.Generic;

namespace Controll.Pages;

public partial class MainPage : ContentPage
{
    private bool   _isTimingVisible      = false;
    private bool   _manualOverride       = false;
    private string _currentTabKey        = "data";
    private bool   _isSwitchingInternally = false;

    private readonly Dictionary<string, ContentView> _pages = new();
    private readonly List<string> _navigationHistory        = new();

    // Timing példányt megőrizzük hogy sensor update működjön
    private Timing? _timingPage;
    private RgbAuto? _rgbAutoPage;
    private bool _isRgbAutoVisible = false;

    // Térerő (RSSI) lekérdezés a csatlakozott eszközről, 3 mp-enként
    private IDispatcherTimer? _rssiTimer;
    private readonly List<int> _rssiHist = new();

    public MainPage()
    {
        InitializeComponent();

        BluetoothManager.Initialize(Plugin.BLE.CrossBluetoothLE.Current.Adapter);

        BluetoothManager.OnConnectionChanged += (isConnected) =>
            UpdateMainConnectionIndicator(isConnected);

        // Szenzor adatok továbbítása a Timing oldalnak
        BluetoothManager.OnDataReceived += OnGlobalDataReceived;

        UpdateMainConnectionIndicator(BluetoothManager.IsConnected);
        SetActiveTab("data");
        LoadContent("data");
    }

    // ── Szenzor adatok fogadása minden oldalhoz ──
    private void OnGlobalDataReceived(string data)
    {
        if (string.IsNullOrWhiteSpace(data)) return;
        if (!data.StartsWith("TMP:")) return;

        var parts = data.Substring(4).Split(':');
        if (parts.Length < 1) return;

        if (float.TryParse(parts[0].Trim().Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out float ntc1))
        {
            float ntc2 = float.NaN;
            if (parts.Length >= 2)
                float.TryParse(parts[1].Trim().Replace(',', '.'),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out ntc2);

            MainThread.BeginInvokeOnMainThread(() =>
                _timingPage?.UpdateSensors(ntc1, ntc2));
        }
    }

    // ══════════════ TAB KEZELÉS ══════════════
    private void OnDataTabClicked(object s, EventArgs e)    => SwitchTab("data");
    private void OnControlTabClicked(object s, EventArgs e) => SwitchTab("controll");
    private void OnNoteTabClicked(object s, EventArgs e)    => SwitchTab("note");
    private void OnRgbTabClicked(object s, EventArgs e)     => SwitchTab("RGB");

    private void SwitchTab(string tabKey)
    {
        if (_currentTabKey != tabKey && !_isSwitchingInternally)
            _navigationHistory.Add(_currentTabKey);

        _isTimingVisible = false;
        _isRgbAutoVisible = false;
        _currentTabKey   = tabKey;
        SetActiveTab(tabKey);
        LoadContent(tabKey);
    }

    private void SetActiveTab(string activeTab)
    {
        ResetAllTabs();
        var activeColor = Color.FromArgb("#FF453A");
        switch (activeTab)
        {
            case "data":     DataTabLabel.TextColor    = activeColor; break;
            case "RGB":      RgbTabLabel.TextColor     = activeColor; break;
            case "controll": ControlTabLabel.TextColor = activeColor; break;
            case "note":     NoteTabLabel.TextColor    = activeColor; break;
        }
    }

    private void ResetAllTabs()
    {
        var white = Color.FromArgb("#FFFFFF");
        DataTabLabel.TextColor    = white;
        ControlTabLabel.TextColor = white;
        NoteTabLabel.TextColor    = white;
        RgbTabLabel.TextColor     = white;
    }

    // ══════════════ CONTENT BETÖLTÉS ══════════════
    private void LoadContent(string pageName)
    {
        // FONTOS: a Data oldal 1mp-es lekérdező timere (_queryTimer) eddig
        // SOHA nem állt le tab-váltáskor - a StopPage() definiálva volt, de
        // sehol nem hívtuk meg. Emiatt a "data" fül elhagyása után a timer
        // örökre a háttérben futott tovább, és minden másodpercben
        // GET_TMP/GET_CTR/GET_RGB írásokat küldött - ez ütközött össze a
        // Settings oldalon futó BLE OTA írásokkal ("prior command is not
        // finished"), sőt a stray szöveges parancsok az OTA bináris
        // adatfolyamba is belekeveredhettek, ami a flash-írást korrumpálta.
        if (ContentArea.Content is Data prevData)
            prevData.StopPage();

        if (pageName == "note")
        {
            ContentArea.Content = new Note();
        }
        else
        {
            if (!_pages.ContainsKey(pageName))
            {
                ContentView page = pageName switch
                {
                    "data"     => new Data(),
                    "RGB"      => new RGB(),
                    "controll" => new Ctrl(),
                    _          => new Data()
                };
                _pages[pageName] = page;
            }
            ContentArea.Content = _pages[pageName];
        }

        // Overlay
        NoConnectionOverlayMain.IsVisible =
            pageName != "note" && !_manualOverride && !BluetoothManager.IsConnected;

        // Oldal init
        if (ContentArea.Content is RGB    rgbPage)  rgbPage.InitializePage();
        if (ContentArea.Content is Ctrl   ctrlPage) ctrlPage.InitializePage();
        if (ContentArea.Content is Data   dataPage) dataPage.InitializePage();
    }

    // ══════════════ TIMING NAVIGÁCIÓ ══════════════
    public void ShowTiming()
    {
        if (_timingPage == null)
            _timingPage = new Timing();

        ContentArea.Content = _timingPage;
        _isTimingVisible    = true;

        // Betöltjük az eszközből az összes beállítást + az aktuális módot
        if (BluetoothManager.IsConnected)
        {
            _ = BluetoothManager.WriteAsync("GET_ALL");
            _ = BluetoothManager.WriteAsync("GET_STATE");
            _timingPage.RequestProx();
        }
    }

    public void ShowControlFromTiming()
    {
        _isTimingVisible = false;
        SwitchTab("controll");
    }

    // ══════════════ RGB AUTOMATIKÁK NAVIGÁCIÓ ══════════════
    public void ShowRgbAuto()
    {
        _rgbAutoPage ??= new RgbAuto();
        ContentArea.Content = _rgbAutoPage;
        _isRgbAutoVisible = true;
        _isTimingVisible = false;
        if (BluetoothManager.IsConnected) _rgbAutoPage.RequestProx();
    }

    public void ShowRgbFromAuto()
    {
        _isRgbAutoVisible = false;
        SwitchTab("RGB");
    }

    // ══════════════ BT ÁLLAPOT ══════════════
    private void UpdateMainConnectionIndicator(bool isConnected)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (isConnected) _ = UpdateRssiAsync(); else SetSignal(null);

            if (!isConnected && _currentTabKey != "note" && !_manualOverride)
                NoConnectionOverlayMain.IsVisible = true;
            else if (isConnected)
                NoConnectionOverlayMain.IsVisible = false;

            // NINCS többé felugró "Nincs aktív Bluetooth kapcsolat" ablak -
            // ez induláskor (amikor még soha nem is volt csatlakozás) és
            // minden lecsatlakozáskor is feleslegesen tolakodó volt. Az
            // overlay (fenti IsVisible) már önmagában egyértelműen jelzi az
            // állapotot, nem kell ehhez külön dialógus.
        });
    }

    // ══════════════ TÉRERŐ ══════════════
    private async Task UpdateRssiAsync()
    {
        var dev = BluetoothManager.ConnectedDevice;
        if (dev == null || !BluetoothManager.IsConnected) { SetSignal(null); return; }
        if (BluetoothManager.OtaMode) return;   // firmware-frissítés alatt nem zavarjuk a BLE forgalmat
        try
        {
            if (await dev.UpdateRssiAsync()) SetSignal(dev.Rssi);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"RSSI: {ex.Message}"); }
    }

    // rssi == null: nincs kapcsolat. Az érték 3 mérés átlaga (a jel ingadozik).
    private void SetSignal(int? rssi)
    {
        if (rssi == null) _rssiHist.Clear();
        else { _rssiHist.Add(rssi.Value); while (_rssiHist.Count > 3) _rssiHist.RemoveAt(0); }

        int? avg = rssi == null ? null : (int)Math.Round(_rssiHist.Average());
        int bars = avg == null ? 0 : avg >= -55 ? 5 : avg >= -65 ? 4 : avg >= -75 ? 3 : avg >= -85 ? 2 : 1;
        var active = bars <= 1 ? Colors.OrangeRed : Colors.LimeGreen;
        var off = Color.FromArgb("#5A5A5E");
        Border[] all = { SigBar1, SigBar2, SigBar3, SigBar4, SigBar5 };
        for (int i = 0; i < all.Length; i++) all[i].BackgroundColor = i < bars ? active : off;
        LblRssi.Text = avg == null ? "--" : $"{avg} dBm";
        LblRssi.TextColor = avg == null ? Colors.Red : Colors.White;
    }

    private void OnBrowseTapped(object s, EventArgs e)
    {
        _manualOverride = true;
        NoConnectionOverlayMain.IsVisible = false;
    }

    private async void OnConnectClicked(object s, EventArgs e)
        => await Shell.Current.GoToAsync("settings");

    private async void OnSettingsClicked(object s, EventArgs e)
        => await Shell.Current.GoToAsync("settings");

    // Android hardveres/gesztus vissza gomb kezelése: ha éppen a Timing
    // (Automatikák) oldalon vagyunk, ne az app lépjen ki, hanem lépjünk
    // vissza a Vezérlés oldalra - ugyanúgy, mint a Timing saját "Vissza"
    // gombjával.
    protected override bool OnBackButtonPressed()
    {
        if (_isTimingVisible)
        {
            ShowControlFromTiming();
            return true; // esemény elfogyasztva - az app nem lép ki/navigál el
        }
        if (_isRgbAutoVisible)
        {
            ShowRgbFromAuto();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        UpdateMainConnectionIndicator(BluetoothManager.IsConnected);
        if (_rssiTimer == null)
        {
            _rssiTimer = Dispatcher.CreateTimer();
            _rssiTimer.Interval = TimeSpan.FromSeconds(3);
            _rssiTimer.Tick += async (s, e) => await UpdateRssiAsync();
        }
        _rssiTimer.Start();
        if (!string.IsNullOrEmpty(_currentTabKey))
            LoadContent(_currentTabKey);
        _ = PrewarmPagesAsync();
    }

    // Az oldalak felépítése (XAML) lassú: az első megjelenés után, a háttérben egymás után előre létrehozzuk őket,
    // hogy a fülváltás / megnyitás ne az érintéskor építse fel az oldalt.
    private bool _prewarmed;
    private async Task PrewarmPagesAsync()
    {
        if (_prewarmed) return;
        _prewarmed = true;
        try
        {
            await Task.Delay(500);
            foreach (var key in new[] { "controll", "RGB", "data" })
            {
                if (_pages.ContainsKey(key)) continue;
                _pages[key] = key switch { "RGB" => new RGB(), "controll" => new Ctrl(), _ => new Data() };
                await Task.Delay(60);   // közben a felület reagálhat
            }
            _timingPage ??= new Timing();
            await Task.Delay(60);
            _rgbAutoPage ??= new RgbAuto();
            // A Beállítások oldal a legnagyobb: egy eldobott példány felépítése bemelegíti a típusbetöltést / JIT-et, így a
            // tényleges megnyitáskor (a Shell mindig új példányt készít) gyorsabban épül fel.
            await Task.Delay(60);
            _ = new Settings();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Előtöltés: {ex.Message}"); }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _rssiTimer?.Stop();
        // Amikor elnavigálunk a MainPage-ről (pl. Settings-re firmware
        // frissítéshez), a Data oldal háttérben futó lekérdező timere
        // enélkül tovább futna és ütközne az OTA BLE írásokkal.
        if (ContentArea.Content is Data activeData)
            activeData.StopPage();
    }
}
