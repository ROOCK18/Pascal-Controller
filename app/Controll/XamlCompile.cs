using Microsoft.Maui.Controls.Xaml;

// A XAML-t fordításkor IL-re alakítja (XamlC) Debug build-ben is. Enélkül Debug-ban az app futás közben értelmezi a XAML-t,
// ami a nagy oldalaknál (Beállítások, Időzítők) másodperces megnyitást okoz.
[assembly: XamlCompilation(XamlCompilationOptions.Compile)]
