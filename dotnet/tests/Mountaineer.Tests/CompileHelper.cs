// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Mountaineer.Tests;

/// <summary>Compiles snippets against the Mountaineer assembly, to test compile-time guarantees.</summary>
public static class CompileHelper
{
    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var tpa = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return tpa
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) is "netstandard.dll" or "mscorlib.dll")
            .Append(typeof(IProblem<>).Assembly.Location)
            .Distinct()
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToArray();
    });

    public static string[] ErrorIds(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest));
        var compilation = CSharpCompilation.Create(
            "Snippet" + Guid.NewGuid().ToString("N"),
            new[] { tree },
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.Id)
            .Distinct()
            .ToArray();
    }

    public const string Prelude = """
        using Mountaineer;
        public struct S { public int V; }
        public struct P : IProblem<S>
        {
            public double Evaluate(in S s) => s.V;
            public void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
            public void Copy(in S s, ref S d) => d = s;
        }
        public struct EP : IEnumerableNeighbourhood<S>
        {
            public double Evaluate(in S s) => s.V;
            public void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
            public void Copy(in S s, ref S d) => d = s;
            public int NeighbourCount(in S c) => 1;
            public void Neighbour(in S c, int i, ref S n) => n.V = c.V + 1;
        }
        public struct RP : IRandomisable<S>
        {
            public double Evaluate(in S s) => s.V;
            public void Neighbour(in S c, ref S n, ref Rng r) => n.V = c.V + 1;
            public void Copy(in S s, ref S d) => d = s;
            public void Randomise(ref S s, ref Rng r) => s.V = r.NextInt(10);
        }
        """;
}
