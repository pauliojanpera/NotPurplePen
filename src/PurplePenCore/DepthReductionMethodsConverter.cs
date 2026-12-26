using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PurplePen
{
    using PurplePen.MapModel;

    // How the user settings keep depth reduction methods: an object with the methods of the uses and those of the process colorants,
    // each by the name of the use or the colorant, and a list of those of the uses of IOF colors. An IOF color is the percentages of
    // its base colors by their names, and white has none. An AM screen is its frequency, its angle and its spot function, and an
    // array of thresholds its size and its thresholds, row by row. The model-based error diffusion is its kind. A method that cannot
    // be read makes the whole object unreadable.
    internal sealed class DepthReductionMethodsConverter : JsonConverter<DepthReductionMethods>
    {
        // The kinds of the methods without parameters.
        private enum MethodKind { ModelBasedErrorDiffusion }

        private sealed record Method(string Name, MethodKind? Kind, float? Frequency, float? Angle, SpotFunction? SpotFunction, int? TileWidth, int? TileHeight, byte[] Thresholds);

        private readonly record struct MethodOfIofColor(Dictionary<string, int> IofColor, InkUse Use, Method Method);

        private sealed record Methods(Dictionary<InkUse, Method> Uses, List<MethodOfIofColor> IofColors, Dictionary<string, Method> ProcessColorants);

        public override DepthReductionMethods Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Methods methods = JsonSerializer.Deserialize<Methods>(ref reader, options);
            try {
                return new DepthReductionMethods(methods.Uses?.ToDictionary(pair => pair.Key, pair => MakeMethod(pair.Value)),
                                                 methods.ProcessColorants?.ToDictionary(pair => Colorant.ProcessColorants.First(colorant => colorant.Name == pair.Key), pair => MakeMethod(pair.Value)),
                                                 methods.IofColors?.ToDictionary(entry => new IofColorUse(MakeIofColor(entry.IofColor), entry.Use), entry => MakeMethod(entry.Method)));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) {
                throw new JsonException("The depth reduction methods cannot be read.", e);
            }
        }

        public override void Write(Utf8JsonWriter writer, DepthReductionMethods value, JsonSerializerOptions options)
        {
            Methods methods = new Methods(
                DescribeMethods(InkUses.All, use => use, value.GetMethodOfUse),
                (value.MethodsOfIofColors.Count > 0) ? value.MethodsOfIofColors.Select(pair => new MethodOfIofColor(
                    pair.Key.IofColor.Parts.ToDictionary(part => part.BaseColor.Name, part => part.Percentage), pair.Key.Use, Describe(pair.Value))).ToList() : null,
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

        private static IofColor MakeIofColor(Dictionary<string, int> percentages)
        {
            return new IofColor(percentages.Select(pair => new IofColorPart(Colorant.IofBaseColors.First(baseColor => baseColor.Name == pair.Key), pair.Value)));
        }

        private static DepthReductionMethod MakeMethod(Method method)
        {
            if (method == null)
                throw new ArgumentNullException(nameof(method));
            if (method.Kind == MethodKind.ModelBasedErrorDiffusion)
                return ModelBasedErrorDiffusion.Instance;
            if (method.Thresholds != null)
                return new ThresholdMethod(method.Name, method.TileWidth ?? 0, method.TileHeight ?? 0, method.Thresholds);
            return ThresholdMethod.AmScreen(method.Name, method.Frequency ?? 0, method.Angle ?? 0, method.SpotFunction ?? SpotFunction.Euclidean);
        }

        private static Method Describe(DepthReductionMethod method)
        {
            if (method is ModelBasedErrorDiffusion)
                return new Method(null, MethodKind.ModelBasedErrorDiffusion, null, null, null, null, null, null);
            if (method is not ThresholdMethod thresholdMethod)
                throw new NotSupportedException("The user settings do not keep a " + method.GetType().Name + ".");
            if (thresholdMethod.IsAmScreen)
                return new Method(method.Name, null, thresholdMethod.Frequency, thresholdMethod.Angle, thresholdMethod.SpotFunction, null, null, null);
            return new Method(method.Name, null, null, null, null, thresholdMethod.TileWidth, thresholdMethod.TileHeight, thresholdMethod.GetThresholds());
        }
    }
}
