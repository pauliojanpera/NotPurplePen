// LocalizedTextConverterTests.cs
//
// Tests of the texts that the views make of the references of the view models.

using System.Globalization;
using NUnit.Framework;
using PurplePen.ViewModels;

namespace AvPurplePen.Tests
{
    /// <summary>
    /// Converts references into texts, as the lines of the recipe panel do.
    /// </summary>
    [TestFixture, SetUICulture("en")]
    public class LocalizedTextConverterTests
    {
        /// <summary>A line begins with a capital letter when its first text is one of the user interface. A path and a name keep their letters.</summary>
        [Test]
        public Task LineBeginsWithACapitalLetterUnlessItBeginsWithAPath()
        {
            return TestSession.Current.Dispatch(() => {
                CultureInfo.CurrentUICulture = new CultureInfo("en");
                LocalizedStringManager.Instance.NotifyLanguageChanged();
                TextReference folder = new TextReference("RecipeQuestion_Folder"), path = TextReference.Literal("exported/pdf");
                Assert.That(Convert(folder, path), Is.EqualTo("Folder · exported/pdf"));
                Assert.That(Convert(path, folder), Is.EqualTo("exported/pdf · folder"));
                Assert.That(Convert(TextReference.Line(new[] { path, folder })), Is.EqualTo("exported/pdf · folder"));
                Assert.That(LocalizedTextConverter.WithCapital.Convert("RecipeQuestion_Folder", typeof(string), null, CultureInfo.InvariantCulture), Is.EqualTo("Folder"));
                Assert.That(Convert(), Is.EqualTo(""));
            }, CancellationToken.None);

            static object? Convert(params TextReference[] line) => LocalizedTextConverter.WithCapital.Convert(line, typeof(string), null, CultureInfo.InvariantCulture);
        }
    }
}
