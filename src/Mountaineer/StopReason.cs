// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

namespace Mountaineer;

/// <summary>Why a run stopped.</summary>
public enum StopReason
{
    /// <summary>The run has not stopped. Never returned by a finished run.</summary>
    None = 0,

    /// <summary>The iteration limit was reached.</summary>
    MaxIterations,

    /// <summary>The time limit was reached.</summary>
    TimeLimit,

    /// <summary>A state at least as good as the target score was found.</summary>
    TargetScore,

    /// <summary>The best score did not improve for the configured number of iterations.</summary>
    NoImprovement,

    /// <summary>The cancellation token was cancelled.</summary>
    Cancelled,

    /// <summary>Steepest ascent found no better neighbour: the current state is a local optimum.</summary>
    LocalOptimum,

    /// <summary>Random restart finished all of its restarts.</summary>
    RestartsCompleted,
}
