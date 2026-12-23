using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // How the user settings keep depth reduction methods: an object with the methods of the uses and those of the process colorants,
    // each by the name of the use or the colorant. An AM screen is its frequency, its angle and its spot function, and an array of
    // thresholds its size and its thresholds, row by row. A method that cannot be read makes the whole object unreadable.
    internal sealed class DepthReductionMethodsConverter : JsonConverter<DepthReductionMethods>
    {
        private sealed record Method(string Name, float? Frequency, float? Angle, SpotFunction? SpotFunction, int? TileWidth, int? TileHeight, byte[] Thresholds);

        private sealed record Methods(Dictionary<InkUse, Method> Uses, Dictionary<string, Method> ProcessColorants);

        public override DepthReductionMethods Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Methods methods = JsonSerializer.Deserialize<Methods>(ref reader, options);
            try {
                return new DepthReductionMethods(methods.Uses?.ToDictionary(pair => pair.Key, pair => MakeMethod(pair.Value)),
                                                 methods.ProcessColorants?.ToDictionary(pair => Colorant.ProcessColorants.First(colorant => colorant.Name == pair.Key), pair => MakeMethod(pair.Value)));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) {
                throw new JsonException("The depth reduction methods cannot be read.", e);
            }
        }

        public override void Write(Utf8JsonWriter writer, DepthReductionMethods value, JsonSerializerOptions options)
        {
            Methods methods = new Methods(
                DescribeMethods(InkUses.All, use => use, value.GetMethodOfUse),
                DescribeMethods(Colorant.ProcessColorants, colorant => colorant.Name, value.GetMethodOfProcessColorant));
            JsonSerializer.Serialize(writer, methods, options);
        }

        // The methods of uses or of colorants, or null for none.
        // all: the uses or the colorants.
        // getKey: gives the key of one of them.
        // getMethod: gives the method of one of them, or null for none.
        private static Dictionary<TKey, Method> DescribeMethods<T, TKey>(IEnumerable<T> all, Func<T, TKey> getKey, Func<T, DepthReductionMethod> getMethod)
        {
            Dictionary<TKey, Method> methods = all.Where(one => getMethod(one) != null).ToDictionary(getKey, one => Describe(getMethod(one)));
            return (methods.Count > 0) ? methods : null;
        }

        private static DepthReductionMethod MakeMethod(Method method)
        {
            if (method == null)
                throw new ArgumentNullException(nameof(method));
            if (method.Thresholds != null)
                return new ThresholdMethod(method.Name, method.TileWidth ?? 0, method.TileHeight ?? 0, method.Thresholds);
            return ThresholdMethod.AmScreen(method.Name, method.Frequency ?? 0, method.Angle ?? 0, method.SpotFunction ?? SpotFunction.Euclidean);
        }

        private static Method Describe(DepthReductionMethod method)
        {
            if (method is not ThresholdMethod thresholdMethod)
                throw new NotSupportedException("The user settings keep threshold methods only, not " + method.GetType().Name + ".");
            if (thresholdMethod.IsAmScreen)
                return new Method(method.Name, thresholdMethod.Frequency, thresholdMethod.Angle, thresholdMethod.SpotFunction, null, null, null);
            return new Method(method.Name, null, null, null, thresholdMethod.TileWidth, thresholdMethod.TileHeight, thresholdMethod.GetThresholds());
        }
    }
}
