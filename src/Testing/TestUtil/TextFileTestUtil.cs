using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;

namespace TestingUtils
{
    // Compares text files with their baselines.
    public static class TextFileTestUtil
    {
        // Compare a text file with its baseline, and fail the test if they differ.
        // newFile: the file to compare.
        // baseline: the path of the baseline, without the suffixes that a variation of it can have.
        public static void CompareTextFileBaseline(string newFile, string baseline)
        {
            CompareTextFileBaseline(newFile, baseline, new Dictionary<string, string>());
        }

        // Compare a text file with its baseline, and fail the test if they differ otherwise than the exceptions allow.
        // newFile: the file to compare.
        // baseline: the path of the baseline, without the suffixes that a variation of it can have.
        // exceptionMap: the lines that can differ, as TestUtil.CompareTextFiles takes them.
        public static void CompareTextFileBaseline(string newFile, string baseline, Dictionary<string, string> exceptionMap)
        {
            baseline = TestUtil.GetSpecificFileName(baseline);

            if (!TestUtil.CompareTextFiles(newFile, baseline, exceptionMap))
                Assert.Fail(string.Format("{0} and {1} do not compare", newFile, baseline));
        }
    }
}
