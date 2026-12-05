## MapArea(recursivetempl)

Chromium's image of recursivetempl has 2 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 40 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 68 levels; see differences/recursivetempl.png.

```
   at Map_Svg.Tests.RenderingComparisonTests.CompareWithReferenceAsync(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 174
   at Map_Svg.Tests.RenderingComparisonTests.MapArea(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 96
   at NUnit.Framework.Internal.TaskAwaitAdapter.GenericAdapter`1.BlockUntilCompleted()
   at NUnit.Framework.Internal.MessagePumpStrategy.NoMessagePumpStrategy.WaitForCompletion(AwaitAdapter awaiter)
   at NUnit.Framework.Internal.AsyncToSyncAdapter.Await(Func`1 invoke)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.RunTestMethod(TestExecutionContext context)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.Execute(TestExecutionContext context)
   at NUnit.Framework.Internal.Execution.SimpleWorkItem.<>c__DisplayClass4_0.<PerformWork>b__0()
   at NUnit.Framework.Internal.ContextUtils.<>c__DisplayClass1_0`1.<DoIsolated>b__0(Object _)

1)    at Map_Svg.Tests.RenderingComparisonTests.CompareWithReferenceAsync(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 174


```

## MapArea(template2)

Chromium's image of template2 has 6 pixels outside the tolerance (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 40 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 120 levels; see differences/template2.png.

```
   at Map_Svg.Tests.RenderingComparisonTests.CompareWithReferenceAsync(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 174
   at Map_Svg.Tests.RenderingComparisonTests.MapArea(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 96
   at NUnit.Framework.Internal.TaskAwaitAdapter.GenericAdapter`1.BlockUntilCompleted()
   at NUnit.Framework.Internal.MessagePumpStrategy.NoMessagePumpStrategy.WaitForCompletion(AwaitAdapter awaiter)
   at NUnit.Framework.Internal.AsyncToSyncAdapter.Await(Func`1 invoke)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.RunTestMethod(TestExecutionContext context)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.Execute(TestExecutionContext context)
   at NUnit.Framework.Internal.Execution.SimpleWorkItem.<>c__DisplayClass4_0.<PerformWork>b__0()
   at NUnit.Framework.Internal.ContextUtils.<>c__DisplayClass1_0`1.<DoIsolated>b__0(Object _)

1)    at Map_Svg.Tests.RenderingComparisonTests.CompareWithReferenceAsync(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/RenderingComparisonTests.cs:line 174


```

## InWebKit(RobotoTest)

WebKit's image of RobotoTest has 136 pixels outside the tolerance of Chromium's (each color channel within the range the other image takes within 1 pixel, give or take 4 levels, or at an edge within 80 levels of it, and within 0.4 of the contrast around it, once both are blurred by 1 pixel), by up to 7 levels; see browsers/webkit/differences/RobotoTest.png.

```
   at Map_Svg.Tests.BrowserCheckDocument.CompareAsync(Browser browser) in src/MapModel/Map_Svg.Tests/BrowserComparisonTests.cs:line 391
   at Map_Svg.Tests.BrowserComparisonTests.CompareWithChromiumAsync(Browser browser, ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/BrowserComparisonTests.cs:line 128
   at Map_Svg.Tests.BrowserComparisonTests.InWebKit(ComparisonCase comparisonCase) in src/MapModel/Map_Svg.Tests/BrowserComparisonTests.cs:line 118
   at NUnit.Framework.Internal.TaskAwaitAdapter.GenericAdapter`1.BlockUntilCompleted()
   at NUnit.Framework.Internal.MessagePumpStrategy.NoMessagePumpStrategy.WaitForCompletion(AwaitAdapter awaiter)
   at NUnit.Framework.Internal.AsyncToSyncAdapter.Await(Func`1 invoke)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.RunTestMethod(TestExecutionContext context)
   at NUnit.Framework.Internal.Commands.TestMethodCommand.Execute(TestExecutionContext context)
   at NUnit.Framework.Internal.Execution.SimpleWorkItem.<>c__DisplayClass4_0.<PerformWork>b__0()
   at NUnit.Framework.Internal.ContextUtils.<>c__DisplayClass1_0`1.<DoIsolated>b__0(Object _)

1)    at Map_Svg.Tests.BrowserCheckDocument.CompareAsync(Browser browser) in src/MapModel/Map_Svg.Tests/BrowserComparisonTests.cs:line 391


```

