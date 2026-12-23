// DepthReductionMethodsConverterTests.cs
//
// Tests of the text by which the user settings keep depth reduction methods.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Tests that depth reduction methods survive their text, and that a text without readable methods is refused.
    /// </summary>
    [TestFixture]
    public class DepthReductionMethodsConverterTests
    {
        private static readonly JsonSerializerOptions options = new JsonSerializerOptions {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower), new DepthReductionMethodsConverter() },
        };

        /// <summary>AM screens, with and without a name of their own, and an array of thresholds are the same after they are read, for the uses, for IOF colors and for a process colorant.</summary>
        [Test]
        public void MethodsSurviveTheirText()
        {
            byte[] thresholds = Enumerable.Range(0, 128 * 96).Select(i => (byte)(1 + i % 255)).ToArray();
            DepthReductionMethods methods = new DepthReductionMethods(
                new Dictionary<InkUse, DepthReductionMethod> {
                    { InkUse.Lines, ThresholdMethod.AmScreen("Fine lines", 150.5F, 22.5F, SpotFunction.Euclidean) },
                    { InkUse.Areas, new ThresholdMethod("Blue noise", 128, 96, thresholds) },
                },
                new Dictionary<Colorant, DepthReductionMethod> { { Colorant.Black, ThresholdMethod.ClusteredDotScreen(3, 1) } },
                new Dictionary<IofColorUse, DepthReductionMethod> {
                    { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Contours", 200, 45, SpotFunction.Euclidean) },
                    { new IofColorUse(IofColor.OliveGreen, InkUse.Areas), new ThresholdMethod("Blue noise", 128, 96, thresholds) },
                    { new IofColorUse(IofColor.White, InkUse.Points), ThresholdMethod.ClusteredDotScreen(3, 1) },
                });

            JsonNode text = JsonSerializer.SerializeToNode(methods, options)!;
            Assert.That(JsonSerializer.Deserialize<DepthReductionMethods>(text.ToJsonString(), options), Is.EqualTo(methods));
            Assert.That(text["Uses"]!["lines"]!.ToJsonString(), Is.EqualTo("""{"Name":"Fine lines","Frequency":150.5,"Angle":22.5,"SpotFunction":"euclidean"}"""));
            Assert.That(text["Uses"]!.AsObject().Select(pair => pair.Key), Is.EqualTo(new[] { "lines", "areas" }));
            Assert.That(text["IofColors"]!.AsArray().Select(entry => entry!["IofColor"]!.ToJsonString() + " " + entry["Use"]), Is.EqualTo(new[] { "{\"Brown\":100} lines", "{\"Yellow\":100,\"Green\":50} areas", "{} points" }));
            Assert.That(text["ProcessColorants"]!.AsObject().Select(pair => pair.Key), Is.EqualTo(new[] { "Black" }));
        }

        /// <summary>No methods are an empty object.</summary>
        [Test]
        public void NoMethodsAreAnEmptyObject()
        {
            Assert.That(JsonSerializer.Serialize(DepthReductionMethods.None, options), Is.EqualTo("{}"));
            Assert.That(JsonSerializer.Deserialize<DepthReductionMethods>("{}", options), Is.EqualTo(DepthReductionMethods.None));
        }

        /// <summary>A use, a colorant or an IOF color that is not one, two methods of one use of an IOF color, and a method that lacks something or has a wrong value, cannot be read.</summary>
        [TestCase("""{"Uses":{"texts":{"Name":"A","Frequency":100,"Angle":0}}}""")]
        [TestCase("""{"Uses":{"none":{"Name":"A","Frequency":100,"Angle":0}}}""")]
        [TestCase("""{"ProcessColorants":{"Purple":{"Name":"A","Frequency":100,"Angle":0}}}""")]
        [TestCase("""{"IofColors":[null]}""")]
        [TestCase("""{"IofColors":[{"IofColor":{"Brown":0},"Use":"lines","Method":{"Name":"A","Frequency":100}}]}""")]
        [TestCase("""{"IofColors":[{"IofColor":{"Pink":100},"Use":"lines","Method":{"Name":"A","Frequency":100}}]}""")]
        [TestCase("""{"IofColors":[{"IofColor":{"Brown":100},"Method":{"Name":"A","Frequency":100}}]}""")]
        [TestCase("""{"IofColors":[{"IofColor":{"Brown":100},"Use":"lines"}]}""")]
        [TestCase("""{"IofColors":[{"Use":"lines","Method":{"Name":"A","Frequency":100}}]}""")]
        [TestCase("""{"IofColors":[{"IofColor":{"Brown":100},"Use":"lines","Method":{"Name":"A","Frequency":100}},{"IofColor":{"Brown":100},"Use":"lines","Method":{"Name":"B","Frequency":150}}]}""")]
        [TestCase("""{"Uses":{"lines":null}}""")]
        [TestCase("""{"Uses":{"lines":{"Frequency":100,"Angle":0}}}""")]
        [TestCase("""{"Uses":{"lines":{"Name":"A","Angle":0}}}""")]
        [TestCase("""{"Uses":{"lines":{"Name":"A","Frequency":-5,"Angle":0}}}""")]
        [TestCase("""{"Uses":{"lines":{"Name":"A","Frequency":100,"SpotFunction":"star"}}}""")]
        [TestCase("""{"Uses":{"lines":{"Name":"A","TileWidth":2,"TileHeight":2,"Thresholds":"AQID"}}}""")]
        [TestCase("""{"Uses":{"lines":{"Name":"A","TileWidth":3,"TileHeight":1,"Thresholds":"AQAD"}}}""")]
        public void WrongMethodsCannotBeRead(string text)
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DepthReductionMethods>(text, options));
        }
    }
}
