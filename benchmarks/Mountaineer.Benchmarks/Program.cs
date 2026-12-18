// Copyright (C) 2026 Mountaineer contributors
// SPDX-License-Identifier: LGPL-3.0-only

using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Mountaineer.Benchmarks.AnnealingBenchmark).Assembly).Run(args);
