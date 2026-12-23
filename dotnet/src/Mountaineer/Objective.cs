// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer;

/// <summary>Which direction counts as better.</summary>
public enum Objective
{
    /// <summary>Lower scores are better. The default.</summary>
    Minimise = 0,

    /// <summary>Higher scores are better.</summary>
    Maximise = 1,
}
