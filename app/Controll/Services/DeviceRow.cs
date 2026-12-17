using Plugin.BLE.Abstractions.Contracts;

namespace Controll.Services;

// Egy sor az eszközlistában: mentett eszköz (hely-névvel) és/vagy most látott eszköz.
public class DeviceRow
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public IDevice? Device { get; set; }   // null: most nincs hatótávban

    // Név nélküli eszköznél a cím végét mutatjuk, hogy a több névtelen eszköz megkülönböztethető legyen.
    private string ShortId => Id.Length > 5 ? Id[^5..].ToUpperInvariant() : Id;
    public string Title => string.IsNullOrWhiteSpace(Location) ? (string.IsNullOrWhiteSpace(Name) ? $"Névtelen eszköz ({ShortId})" : Name) : Location;
    public string Subtitle
    {
        get
        {
            string range = Device != null ? $"hatótávban ({Device.Rssi} dBm)" : "nincs hatótávban";
            string name = string.IsNullOrWhiteSpace(Name) ? "nincs név" : Name;
            return string.IsNullOrWhiteSpace(Location) ? $"{name} · {range} · ✎ a hely megadásához" : $"{name} · {range}";
        }
    }
}
