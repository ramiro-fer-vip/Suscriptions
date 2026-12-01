using System.Runtime.CompilerServices;
using Suscripciones.Core.Localization;

namespace Suscripciones.Tests;

internal static class TestInit
{
    /// <summary>Las pruebas que comprueban textos esperan español, sin importar el idioma de Windows donde corren.</summary>
    [ModuleInitializer]
    internal static void UseSpanish() => Loc.SetLanguage("es");
}
