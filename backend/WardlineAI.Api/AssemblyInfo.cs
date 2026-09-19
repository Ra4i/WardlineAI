using System.Runtime.CompilerServices;

// Lets WardlineAI.Api.Tests see this assembly's `internal` members — used
// sparingly, currently only by PlanGeneratorServiceTests to test the raw
// task template library's own integrity (unique ids, full mode/level
// coverage, real dimensions) the way test_planning.py's Python original did
// before TASK-012 moved plan generation here; Python has no private/internal
// distinction, so those tests read the library directly.
[assembly: InternalsVisibleTo("WardlineAI.Api.Tests")]
