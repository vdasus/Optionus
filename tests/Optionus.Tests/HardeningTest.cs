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
		public void CompletionsIgnoreLeadingWhitespace ()
		{
			var c = new CommandSet ("s") {
				new Command ("foo"),
				new Command ("bar"),
			};
			Assert.Equal (new[]{"foo"}, c.GetCompletions ("  f x").ToArray ());
		}
	}
}
