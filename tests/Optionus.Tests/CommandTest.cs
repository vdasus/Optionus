//
// CommandSetTest.cs
//
// Authors:
//  Jonathan Pryor <Jonathan.Pryor@microsoft.com>
//
// Copyright (C) 2017 Microsoft (http://www.microsoft.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
// 
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;

using Optionus;


using Xunit;

namespace Optionus.Tests
{
	[Trait ("Category", "Unit")]
	public class CommandTest
	{
		[Fact]
		public void Constructor_NameRequired ()
		{
			Assert.Throws<ArgumentNullException> (() => new Command (name: null, help: null));
		}

		[Fact]
		public void Constructor ()
		{
			var c = new Command ("command", "help");
			Assert.Equal ("command", c.Name);
			Assert.Equal ("help",    c.Help);
		}

		[Fact]
		public void Invoke_CallsRun ()
		{
			bool runInvoked = false;
			var c = new Command ("command") {
				Run = v => runInvoked = true,
			};
			Assert.Equal (0, c.Invoke (null));
			Assert.True (runInvoked);
		}

		[Fact]
		public void Invoke_RequiresNothing ()
		{
			var c = new Command ("c");
			Assert.Equal (0, c.Invoke (null));
		}

		[Fact]
		public void Invoke_UsesOptions ()
		{
			bool showHelp = false;
			var c = new Command ("c") {
				Options = new OptionSet {
					{ "help", v => showHelp = v != null },
				},
			};
			Assert.Equal (0, c.Invoke (new [] { "--help" }));
			Assert.True (showHelp);
		}
	}
}

