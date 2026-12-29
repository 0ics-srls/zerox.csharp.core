§MBEL:5.0

# Technical facts

[STACK]
@dotnet::SDK 10.0.400 (global.json latestFeature),C# 14,zerox.csharp.core.slnx,CPM + transitive pinning,artifacts output,version.build → 2.0.<n> (major.minor in Directory.Build.props)
@tests::xunit.v3.mtp-v2 4.0.2 + AwesomeAssertions 9.6.0,Microsoft Testing Platform;names Should_<Outcome>_When<Condition>
@ui::Avalonia 12.1.4 + Avalonia.Headless 12.1.4 (HeadlessUnitTestSession + plain [Fact];Avalonia.Headless.XUnit 12.1.4 incompatible with xunit v3 4.x);UI thread in tests = SynchronizationContext.Current is AvaloniaSynchronizationContext,never Dispatcher.UIThread.CheckAccess() (true on any thread headless)
@lint::gate = the build,0 warnings+0 errors (©User 2026-12-29:warnings as errors always on;-warnaserror covers MSBuild too;Directory.Build.props TreatWarningsAsErrors,AnalysisLevel latest;.editorconfig = the plugin pack's CA rules + CA2007,off in tests/);no format check (©User 2026-12-29);ast-grep scan --off=no-sealed-class (sgconfig.yml → .ast-grep/{_shared,csharp,shell});shellcheck on tools/*.sh
@location::origin = github.com/0ics-srls/zerox.csharp.core (private,2026-10-27);working copies = assetforge submodule externals/zerox.csharp.core + ~/dev/zerox.csharp.core,both clones of origin;commits made in a working copy are pushed to origin at once (never left only in one copy)
@ai-agent::the set is the Claude Code plugin dev@ai-agent (/dev:* commands),no submodule since 2026-12-29;MCP lsai + cvm (.mcp.json)

@packages::Core:FastDeepCloner 1.3.6,ObjectsComparer 1.4.1;Ef:EF Core Relational 10.0.13,DevExtreme.AspNet.Data 5.1.0,Microsoft.AspNetCore.OpenApi 10.0.13;tests:Sqlite 10.0.13,Npgsql 10.0.3,TestHost,TimeProvider.Testing,Scalar
@release::tag v<major>.<minor>.<patch> on main + CHANGELOG.md;last v2.0.0 (2026-12-29);version.build = 0

[CATALOG]
@docs/catalog.md::what the library offers by need (type + file),entry point for LSAI lookups
!rule::public surface changed → catalog updated in same commit

[NOT PORTED]
!old source copy deleted 2026-10-26 (©User:"se servirà vado a recuperare il codice") → ask the user for the old code when a stage needs it
?charts (own stage,ScottPlot.Avalonia 5)::old Zerox.Wpf.Core/Core/Data/{ChartSeriesSource,IChartDataSourceTP (IChartDataSource*,IChartDataProvider),MixClassPalette,HistCurveSegments,DataSeriesBase (DataSeriesTag colors)} + ViewBars,View3D,ActivateForChart;Core/Wpf/Renderable/ScottPlotWrittableBitmapRenderable
✗Zerox.Wpf.Danger::never ported (10 files:MbfWrapper photo blobs,SimulatedShootSynthesizer,MyColors,MetaTypeEnum,IElaboration,IImageWrapper,IByteBuffer/DataWithSize,NetWorkAround Windows hooks = product/Windows code;LittleEndianNumbers → BinaryPrimitives)
✗dropped by decision::ActionsContext,Auth* commands,P80 machine code,Mongo persistor

[GOTCHAS]
!postgres-port::tools/test-postgres.sh default 55432 lies in the Windows dynamic range→"connection refused";ZEROX_EF_POSTGRES_PORT=53714
!devextreme::Take bounds the GROUPS,null/"" first in key order→exclude empties in the filter,¬after the take;client filters arrive as JsonElements→LoadConversion.BoundFilter,the one binding road
!lsai::index keeps deleted files until reopened→prove absence with ls+git;empty result while indexing ¬= zero matches
!openapi::Sample.json is rewritten by OpenApiDocumentTests→read its diff
!openapi-interceptors::a project calling AddOpenApi itself references Microsoft.AspNetCore.OpenApi directly,else CS9137;a public test controller enters Sample.json→ApiExplorerSettings GroupName of its own
!analyzers::async tests:DisposeAsync ¬Dispose (CA1849),no ConfigureAwait (xUnit1030);a lambda over a disposable awaits inside (CA2025)
!msbuild::'--' in an XML comment of a .props breaks restore silently (MSB4024)

[COMMANDS]
@build::dotnet build zerox.csharp.core.slnx -warnaserror
@fast-tests::dotnet test --solution zerox.csharp.core.slnx -- --filter-not-trait "Category=Integration"
@all-tests::dotnet test --solution zerox.csharp.core.slnx
@verify::tools/verify.sh ([k/3] build,tests,ast-grep)
@postgres::tools/test-postgres.sh (Docker);part of @gate-final in j-settings.md
