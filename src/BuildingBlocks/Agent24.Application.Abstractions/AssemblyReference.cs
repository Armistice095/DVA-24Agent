using System.Reflection;

namespace Agent24.Application.Abstractions;

/// <summary>Point d'ancrage de l'assembly (tests d'architecture, scan de handlers).</summary>
public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
