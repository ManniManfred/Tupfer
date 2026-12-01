using Avalonia.Data;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.Views;

/// <summary>
/// Übersetzter Text in XAML: <c>Header="{l:Tr '_Speichern'}"</c> mit <c>xmlns:l="using:Tupfer.Designer.Views"</c>.
/// Der deutsche Text ist der Schlüssel (siehe <see cref="Loc"/>); die Bindung folgt einem Sprachwechsel sofort.
/// </summary>
public class TrExtension(string text)
{
    public string Text { get; } = text;

    public object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding(nameof(LocText.Value)) { Source = Loc.Text(Text), Mode = BindingMode.OneWay };
}
