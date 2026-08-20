using System.Globalization;

namespace HuaweiSwitchManager.Services;

public static class LocalizationService
{
    public static string Language { get; private set; } = GetSystemLanguage();
    public static event Action? LanguageChanged;

    private static readonly Dictionary<string, string> Tr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AppTitle"] = "Huawei Switch Manager",
        ["SelectSwitch"] = "Switch seçin",
        ["NoConnection"] = "Bağlantı yok",
        ["RefreshPorts"] = "↻  Portları Yenile",
        ["System"] = "⚙  Sistem",
        ["Operations"] = "◫  Operasyon",
        ["SaveConfig"] = "✓  Config Kaydet",
        ["Cli"] = "⌨  CLI",
        ["Switches"] = "Switchler",
        ["Devices"] = "CİHAZLAR",
        ["AddSwitch"] = "+  Switch Ekle",
        ["ForgetLogin"] = "Girişi Unut",
        ["Delete"] = "Sil",
        ["Ports"] = "Portlar",
        ["PortSub"] = "  •  tam durum görünümü",
        ["DoubleClickEdit"] = "Çift tık: Port düzenle",
        ["FrontPanel"] = "Switch Ön Paneli",
        ["FrontPanelSub"] = "Porta tıklayarak listede seç",
        ["SelectedPort"] = "SEÇİLİ PORT",
        ["NoPortSelected"] = "Port seçilmedi",
        ["Edit"] = "Düzenle",
        ["State"] = "DURUM",
        ["Description"] = "AÇIKLAMA",
        ["CliActivity"] = "CLI Aktivitesi",
        ["Clear"] = "Temizle",
        ["TotalPort"] = "TOPLAM PORT",
        ["PortUp"] = "PORT UP",
        ["PortDown"] = "PORT DOWN",
        ["Session"] = "AKTİF OTURUM",
        ["Ready"] = "Yönetim paneli hazır.",
        ["TerminalNote"] = "Komut güvenliği etkin. Yapılandırma komutları onay alınmadan gönderilmez.",
        ["DiagnosticsTitle"] = "Sistem Kontrolleri",
        ["DiagnosticsSub"] = "sistem görünümü",
        ["RefreshView"] = "↻  Görünümü Yenile",
        ["OperationsTitle"] = "Operasyon Merkezi",
        ["RefreshPanel"] = "↻  Bu Paneli Yenile",
        ["DeleteSwitchTitle"] = "Switch Sil",
        ["DeleteSwitchConfirm"] = "{0} listeden silinsin mi?",
        ["DeleteActiveSwitchConfirm"] = "{0} aktif durumda. Bağlantı kapatılıp switch listeden silinsin mi?",
        ["UnsavedBeforeDelete"] = "{0} üzerinde kaydedilmemiş konfigürasyon değişiklikleri var. Silmeden önce kaydetmek ister misiniz?",
        ["DeleteCompleted"] = "Switch listeden kaldırıldı.",
        ["DeleteFailed"] = "Switch silinemedi.",
    };

    private static readonly Dictionary<string, string> En = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AppTitle"] = "Huawei Switch Manager",
        ["SelectSwitch"] = "Select a switch",
        ["NoConnection"] = "Disconnected",
        ["RefreshPorts"] = "↻  Refresh Ports",
        ["System"] = "⚙  System",
        ["Operations"] = "◫  Operations",
        ["SaveConfig"] = "✓  Save Config",
        ["Cli"] = "⌨  CLI",
        ["Switches"] = "Switches",
        ["Devices"] = "DEVICES",
        ["AddSwitch"] = "+  Add Switch",
        ["ForgetLogin"] = "Forget Login",
        ["Delete"] = "Delete",
        ["Ports"] = "Ports",
        ["PortSub"] = "  •  full status view",
        ["DoubleClickEdit"] = "Double-click: edit port",
        ["FrontPanel"] = "Switch Front Panel",
        ["FrontPanelSub"] = "Click a port to select it",
        ["SelectedPort"] = "SELECTED PORT",
        ["NoPortSelected"] = "No port selected",
        ["Edit"] = "Edit",
        ["State"] = "STATE",
        ["Description"] = "DESCRIPTION",
        ["CliActivity"] = "CLI Activity",
        ["Clear"] = "Clear",
        ["TotalPort"] = "TOTAL PORTS",
        ["PortUp"] = "PORTS UP",
        ["PortDown"] = "PORTS DOWN",
        ["Session"] = "ACTIVE SESSION",
        ["Ready"] = "Management panel is ready.",
        ["TerminalNote"] = "Command protection is active. Configuration commands require confirmation before execution.",
        ["DiagnosticsTitle"] = "System Checks",
        ["DiagnosticsSub"] = "system view",
        ["RefreshView"] = "↻  Refresh View",
        ["OperationsTitle"] = "Operations Center",
        ["RefreshPanel"] = "↻  Refresh Panel",
        ["DeleteSwitchTitle"] = "Delete Switch",
        ["DeleteSwitchConfirm"] = "Delete {0} from the list?",
        ["DeleteActiveSwitchConfirm"] = "{0} is currently connected. Disconnect and delete it from the list?",
        ["UnsavedBeforeDelete"] = "{0} has unsaved configuration changes. Save them before deleting?",
        ["DeleteCompleted"] = "Switch removed from the list.",
        ["DeleteFailed"] = "The switch could not be deleted.",
    };


    private static string GetSystemLanguage()
    {
        // Follow Windows UI culture on first launch.
        // Turkish -> TR, every other UI language -> EN.
        var twoLetter = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return twoLetter.Equals("tr", StringComparison.OrdinalIgnoreCase) ? "tr" : "en";
    }

    public static void SetLanguage(string lang)
    {
        Language = lang.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        var source = Language == "en" ? En : Tr;
        return source.TryGetValue(key, out var value) ? value : key;
    }
}
