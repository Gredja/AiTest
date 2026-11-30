// Fixture parallelism also lives in .runsettings (NumberOfTestWorkers=1, per-run override
// used by test-parallel-rerun.ps1 with 8) — runsettings/CLI is the single knob; never add
// a LevelOfParallelism attribute here, it would defeat the CLI override
[assembly: Parallelizable(ParallelScope.Fixtures)]
