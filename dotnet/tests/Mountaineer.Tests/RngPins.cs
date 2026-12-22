// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer.Tests;

/// <summary>
/// Reference outputs for xoshiro256** seeded through SplitMix64, computed independently of this
/// library (a direct transcription of the reference C code).
/// </summary>
internal static class RngPins
{
    public static readonly ulong[] Seed42 = { 1546998764402558742UL, 6990951692964543102UL, 12544586762248559009UL };
}
