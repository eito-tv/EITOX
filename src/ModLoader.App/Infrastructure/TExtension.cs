using System.Windows.Markup;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A text of the pages in the language of EITOX: <c>Text="{inf:T 'Guardar'}"</c>, and inside a binding
/// <c>StringFormat={inf:T 'Quitar {0}'}</c>. What is written is the Spanish, the key of the list (<see cref="Lang"/>);
/// one that begins with a hole needs <c>{}</c> before it, as always in XAML.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string text) : MarkupExtension
{
    [ConstructorArgument("text")]
    public string Text { get; set; } = text;

    public override object ProvideValue(IServiceProvider serviceProvider) => Lang.T(Text.StartsWith("{}", StringComparison.Ordinal) ? Text[2..] : Text);
}
