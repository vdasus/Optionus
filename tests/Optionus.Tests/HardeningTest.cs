using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using Optionus;

using Xunit;

namespace Optionus.Tests
{
	[Trait ("Category", "Unit")]
	public class HardeningTest {

		class TrackingSource : ArgumentSource {
			public bool Disposed;

			public override string[] GetNames () => new[]{"@track"};
			public override string Description => "tracking";

			public override bool GetArguments (string value, out IEnumerable<string> replacement)
			{
				replacement = value == "@track" ? Iterate () : null;
				return replacement != null;
			}

			IEnumerable<string> Iterate ()
			{
				try {
					yield return "-az";
					yield return "unreached";
				}
				finally {
					Disposed = true;
				}
			}
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void OpenSourceIsDisposedWhenParseThrows ()
		{
			var source = new TrackingSource ();
			var p = new OptionSet () {
				{ "a", v => {} },
				source,
			};
			Assert.Throws<OptionException> (() => p.Parse (new[]{"@track"}));
			Assert.True (source.Disposed);
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void SelfIncludingResponseFileIsRejected ()
		{
			string file = Path.GetTempFileName ();
			try {
				File.WriteAllText (file, "-v @" + file);
				int verbose = 0;
				var p = new OptionSet () {
					{ "v", v => ++verbose },
					new ResponseFileSource (),
				};
				var e = Assert.Throws<OptionException> (() => p.Parse (new[]{"@" + file}));
				Assert.Equal ("@" + file, e.OptionName);
			}
			finally {
				File.Delete (file);
			}
		}

		[Fact]
		public void ResponseFileIsReadAndClosed ()
		{
			string file = Path.GetTempFileName ();
			try {
				File.WriteAllText (file, "-n \"a b\"\nrest");
				string n = null;
				var p = new OptionSet () {
					{ "n=", v => n = v },
					new ResponseFileSource (),
				};
				var extra = p.Parse (new[]{"@" + file});
				Assert.Equal ("a b", n);
				Assert.Equal (new[]{"rest"}, extra);
				File.Delete (file); // fails on Windows if the reader were still open
			}
			finally {
				if (File.Exists (file))
					File.Delete (file);
			}
		}

		[Fact]
		public void TypedValuesIgnoreCurrentCulture ()
		{
			var saved = CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture = new CultureInfo ("lt-LT"); // decimal comma
				double ratio = 0;
				var p = new OptionSet () {
					{ "r=", (double v) => ratio = v },
				};
				p.Parse (new[]{"-r=1.5"});
				Assert.Equal (1.5, ratio);
			}
			finally {
				CultureInfo.CurrentCulture = saved;
			}
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void MissingResponseFileRaisesOptionException ()
		{
			string file = Path.Combine (Path.GetTempPath (), Guid.NewGuid ().ToString ("N"));
			var p = new OptionSet () {
				{ "v", v => {} },
				new ResponseFileSource (),
			};
			var e = Assert.Throws<OptionException> (() => p.Parse (new[]{"@" + file}));
			Assert.Equal (file, e.OptionName);
			Assert.IsType<FileNotFoundException> (e.InnerException);
		}

		[Fact]
		public void RequiredOptionBeforeDoubleDashIsReportedWithDefaultHandler ()
		{
			string o = null;
			var files = new List<string> ();
			var p = new OptionSet () {
				{ "o=", v => o = v },
				{ "<>", v => files.Add (v) },
			};
			var e = Assert.Throws<OptionException> (() => p.Parse (new[]{"-o", "--", "x"}));
			Assert.Equal ("-o", e.OptionName);
			Assert.Empty (files);
		}

		[Fact]
		public void BooleanSuffixIsNotAppliedToOptionsWithValues ()
		{
			int count = 5;
			string n = null;
			var p = new OptionSet () {
				{ "count=", (int v) => count = v },
				{ "n=", v => n = v },
			};
			var extra = p.Parse (new[]{"--count-", "-n-"});
			Assert.Equal (5, count);
			Assert.Equal (new[]{"--count-"}, extra);
			Assert.Equal ("-", n);
		}

		[Fact]
		public void CommandHelpWithBracesIsWrittenAsIs ()
		{
			var output = new StringWriter ();
			var c = new CommandSet ("s", output, new StringWriter ()) {
				new Command ("x", "emits } and {braces}"),
			};
			Assert.Equal (0, c.Run (new[]{"help"}));
			Assert.Contains ("emits } and {braces}", output.ToString ());
		}

		[Fact]
		public void CompletionsIgnoreLeadingWhitespace ()
		{
			var c = new CommandSet ("s") {
				new Command ("foo"),
				new Command ("bar"),
			};
			Assert.Equal (new[]{"foo"}, c.GetCompletions ("  f x").ToArray ());
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void DoubleDashReachesTheSubCommand ()
		{
			bool force = false;
			List<string> args = null;
			var c = new CommandSet ("t", new StringWriter (), new StringWriter ()) {
				new Command ("rm") {
					Options = new OptionSet () { { "f", v => force = v != null } },
					Run = a => args = a.ToList (),
				},
				new CommandSet ("nested") {
					new Command ("rm") {
						Options = new OptionSet () { { "f", v => force = v != null } },
						Run = a => args = a.ToList (),
					},
				},
				new Command ("raw") { Run = a => args = a.ToList () },
			};
			Assert.Equal (0, c.Run (new[]{"rm", "a", "--", "-f"}));
			Assert.False (force);
			Assert.Equal (new[]{"a", "-f"}, args);

			Assert.Equal (0, c.Run (new[]{"nested", "rm", "--", "-f", "--", "b"}));
			Assert.False (force);
			Assert.Equal (new[]{"-f", "--", "b"}, args);

			// A command without Options gets plain arguments, as before.
			Assert.Equal (0, c.Run (new[]{"raw", "--", "-f"}));
			Assert.Equal (new[]{"-f"}, args);

			Assert.Equal (0, c.Run (new[]{"rm", "-f", "a"}));
			Assert.True (force);
			Assert.Equal (new[]{"a"}, args);
		}

		[Fact]
		public void OnlyTheFirstDoubleDashIsConsumed ()
		{
			var p = new OptionSet () { { "a", v => {} } };
			Assert.Equal (new[]{"git", "checkout", "--", "file"},
					p.Parse (new[]{"--", "git", "checkout", "--", "file"}));
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void ValueOnOptionWithoutValueIsRejected ()
		{
			bool force = false;
			var p = new OptionSet () { { "force", v => force = v != null } };
			var e = Assert.Throws<OptionException> (() => p.Parse (new[]{"--force=false"}));
			Assert.Equal ("--force", e.OptionName);
			Assert.False (force);
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void HelpOptionOfNestedSetDoesNotRunTheCommand ()
		{
			bool ran = false, help = false;
			var output = new StringWriter ();
			var c = new CommandSet ("t", output, new StringWriter ()) {
				new CommandSet ("db") {
					{ "help", "show help", v => help = v != null },
					new Command ("drop") {
						Options = new OptionSet () { { "x", "drop option", v => {} } },
						Run = a => ran = true,
					},
				},
			};
			Assert.Equal (0, c.Run (new[]{"db", "drop", "--help"}));
			Assert.False (ran);
			Assert.True (help);
			Assert.Contains ("drop option", output.ToString ());
		}

		[Theory]
		[InlineData ("--message=a\nb", "a\nb")]
		[InlineData ("-m=a\n", "a\n")]
		public void ValueKeepsLineBreaks (string argument, string expected)
		{
			string m = null;
			var p = new OptionSet () { { "m|message=", v => m = v } };
			Assert.Empty (p.Parse (new[]{argument}));
			Assert.Equal (expected, m);
		}

		[Fact]
		public void ResponseFileKeepsEmptyQuotedArgumentsAndSplitsOnTabs ()
		{
			Assert.Equal (new[]{"-n", "", "--force", "a\tb", ""},
					ArgumentSource.GetArguments (new StringReader ("-n \"\"\t--force  'a\tb'\n\n''")));
		}

		[Fact]
		public void ReplacedOptionDropsItsAliases ()
		{
			string called = null;
			var p = new OptionSet () { { "a|alpha|x", v => called = "old" } };
			var other = new OptionSet () { { "b|x", v => called = "new" } };
			p [0] = other [0];
			Assert.Equal (new[]{"--alpha"}, p.Parse (new[]{"--alpha", "-x"}));
			Assert.Equal ("new", called);
		}

		[Fact]
		[Trait ("Category", "Security")]
		public void HelpIsNotTakenAsTheValueOfACommandOption ()
		{
			string m = null;
			bool help = false, ran = false;
			var c = new CommandSet ("t", new StringWriter (), new StringWriter ()) {
				new Command ("commit") {
					Options = new OptionSet () {
						{ "m=", v => m = v },
						{ "help", v => help = v != null },
					},
					Run = a => ran = true,
				},
			};
			var e = Assert.Throws<OptionException> (() => c.Run (new[]{"commit", "--help", "-m"}));
			Assert.Equal ("-m", e.OptionName);
			Assert.True (help);
			Assert.False (ran);
			Assert.Null (m);
		}

		[Theory]
		[Trait ("Category", "Security")]
		[InlineData ("--force+=false", "--force+")]
		[InlineData ("--force-=true", "--force-")]
		[InlineData ("-f+:", "-f+")]
		public void ValueAfterBooleanSuffixIsRejected (string argument, string optionName)
		{
			bool called = false;
			var p = new OptionSet () { { "f|force", v => called = true } };
			var e = Assert.Throws<OptionException> (() => p.Parse (new[]{argument}));
			Assert.Equal (optionName, e.OptionName);
			Assert.False (called);
		}

		[Fact]
		public void DeeplyNestedSetUsesTheWritersOfTheOuterSet ()
		{
			var output = new StringWriter ();
			var error = new StringWriter ();
			var command = new Command ("x");
			var outer = new CommandSet ("outer", output, error) {
				new CommandSet ("mid") {
					new CommandSet ("inner") { command },
				},
			};
			Assert.Same (output, command.CommandSet.Out);
			Assert.Same (error, command.CommandSet.Error);
		}

		[Fact]
		public void ResponseFileReadErrorRaisesOptionException ()
		{
			// Both files open without an error and fail on the first read.
			const string unreadable = "/proc/self/mem";
			if (File.Exists (unreadable)) {
				AssertReadError (unreadable);
				return;
			}
			string file = Path.GetTempFileName ();
			try {
				File.WriteAllText (file, "-v");
				using (var locked = new FileStream (file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
					locked.Lock (0, locked.Length);
					AssertReadError (file);
				}
			}
			finally {
				File.Delete (file);
			}
		}

		static void AssertReadError (string file)
		{
			var p = new OptionSet () { new ResponseFileSource () };
			var e = Assert.Throws<OptionException> (() => p.Parse (new[]{"@" + file}));
			Assert.Equal (file, e.OptionName);
			Assert.IsAssignableFrom<IOException> (e.InnerException);
		}
	}
}
