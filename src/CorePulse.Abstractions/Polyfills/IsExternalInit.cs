#if NETSTANDARD2_0
// Polyfill que habilita accessors `init` e records em netstandard2.0.
// Em .NET 5+ esse tipo já existe em System.Runtime.CompilerServices.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
#endif