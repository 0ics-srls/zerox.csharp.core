§MBEL:5.0

# Technical facts

[STACK]
@dotnet::SDK 10.0.400 (global.json latestFeature),C# 14,zerox.csharp.core.slnx,CPM + transitive pinning,artifacts output,version.build → 1.0.<n>
@tests::xunit.v3.mtp-v2 4.0.2 + AwesomeAssertions 9.6.0,Microsoft Testing Platform;names Should_<Outcome>_When<Condition>
@ui::Avalonia 12.1.4 + Avalonia.Headless 12.1.4 (HeadlessUnitTestSession + plain [Fact];Avalonia.Headless.XUnit 12.1.4 incompatible with xunit v3 4.x);UI thread in tests = SynchronizationContext.Current is AvaloniaSynchronizationContext,never Dispatcher.UIThread.CheckAccess() (true on any thread headless)
@lint::gate = the build (Directory.Build.props TreatWarningsAsErrors,AnalysisLevel latest;.editorconfig = the plugin pack's CA rules + CA2007,off in tests/);no format check (©User 2026-12-29);ast-grep scan --off=no-sealed-class (sgconfig.yml → .ast-grep/{_shared,csharp,shell});shellcheck on tools/*.sh
@location::origin = github.com/0ics-srls/zerox.csharp.core (private,2026-10-27);working copies = assetforge submodule externals/zerox.csharp.core + ~/dev/zerox.csharp.core,both clones of origin;commits made in a working copy are pushed to origin at once (never left only in one copy)
@ai-agent::the set is the Claude Code plugin dev@ai-agent (/dev:* commands),no submodule since 2026-12-29;MCP lsai + cvm (.mcp.json)

[CATALOG]
@docs/catalog.md::what the library offers by need (type + file),entry point for LSAI lookups
!rule::public surface changed → catalog updated in same commit

[NOT PORTED]
!old source copy deleted 2026-10-26 (©User:"se servirà vado a recuperare il codice") → ask the user for the old code when a stage needs it
?charts (own stage,ScottPlot.Avalonia 5)::old Zerox.Wpf.Core/Core/Data/{ChartSeriesSource,IChartDataSourceTP (IChartDataSource*,IChartDataProvider),MixClassPalette,HistCurveSegments,DataSeriesBase (DataSeriesTag colors)} + ViewBars,View3D,ActivateForChart;Core/Wpf/Renderable/ScottPlotWrittableBitmapRenderable
✗Zerox.Wpf.Danger::never ported (10 files:MbfWrapper photo blobs,SimulatedShootSynthesizer,MyColors,MetaTypeEnum,IElaboration,IImageWrapper,IByteBuffer/DataWithSize,NetWorkAround Windows hooks = product/Windows code;LittleEndianNumbers → BinaryPrimitives)
✗dropped by decision::ActionsContext,Auth* commands,P80 machine code,Mongo persistor

[COMMANDS]
@build::dotnet build zerox.csharp.core.slnx
@fast-tests::dotnet test --solution zerox.csharp.core.slnx -- --filter-not-trait "Category=Integration"
@all-tests::dotnet test --solution zerox.csharp.core.slnx
@verify::tools/verify.sh ([k/3] build,tests,ast-grep)
