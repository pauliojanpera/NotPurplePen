using System;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using PurplePen;

namespace Map_Svg.Tests
{
    // Gives each test of a fixture the measurement system of the United States, which is not metric, so that an event
    // without paper of its own prints on Letter, as in the baselines. Without it, Util.IsCurrentCultureMetric takes the
    // measurement system from the region of the machine on Windows and from the locale of LC_MEASUREMENT on Linux, and
    // not from the culture that SetCulture gives the test. The override is the test thread's, which loads the event.
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class UsMeasurementSystemAttribute : Attribute, ITestAction
    {
        // The action applies to each test of the fixture.
        public ActionTargets Targets
        {
            get { return ActionTargets.Test; }
        }

        // Give the test the measurement system of the United States.
        // test: the test.
        public void BeforeTest(ITest test)
        {
            Util.MetricOverrideForTesting = false;
        }

        // Give the measurement system back to the machine.
        // test: the test.
        public void AfterTest(ITest test)
        {
            Util.MetricOverrideForTesting = null;
        }
    }
}
