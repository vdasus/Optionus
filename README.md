# Optionus

A small, dependency-free command-line option parser for .NET, in the style of Perl's `Getopt::Long`.

Optionus is a maintained fork of [Mono.Options](https://github.com/mono/mono/tree/main/mcs/class/Mono.Options),
which itself grew out of [NDesk.Options](http://www.ndesk.org/Options). Both upstream projects are no longer
actively maintained. Optionus keeps the API and behaviour, targets current .NET, and fixes a few long-standing
issues.

## Authors and credits

Optionus is based on the work of the original authors:

- **Jonathan Pryor**: original author of NDesk.Options and Mono.Options
- **Federico Di Gregorio**: contributor
- **Rolf Bjarne Kvinge**: contributor (Xamarin)
- Novell, Xamarin Inc and Microsoft Corporation: copyright holders of the upstream code

Fork maintained by **vdasus**.

## Features

- Single source file, no dependencies
- Option prototypes: `"v|verbose"`, `"n|name="` (required value), `"l|level:"` (optional value)
- Short, long and Windows-style prefixes: `-v`, `--verbose`, `/verbose`
- Values as `-n=foo`, `-n:foo`, `-n foo`
- Bundling: `-abc` is the same as `-a -b -c`; `-Dname=value`. In a bundle everything after the option letter is the value, as in getopt: `-vn=foo` gives `n` the value `=foo`, while `-n=foo` gives `foo`. Write `-vnfoo` or `-v -n=foo`
- Boolean switches: `-x+` / `-x-`
- Typed values through `TypeConverter`: `int`, `enum`, `Nullable<T>`, custom types
- Key/value options: `-Dkey=value`
- `--` stops option processing
- Response files: `@args.txt`
- Generated help text: `WriteOptionDescriptions`
- Git-style sub-commands with `CommandSet` and `Command`

## Target frameworks

- `netstandard2.0` (.NET Framework 4.6.1+, .NET Core 2.0+, Mono)
- `net10.0`

## Installation

```
dotnet add package Optionus
```

## Quick start

```csharp
using Optionus;

bool showHelp = false;
int verbosity = 0;
string? output = null;
var names = new List<string>();

var options = new OptionSet {
    "Usage: greet [OPTIONS]+ NAME...",
    "",
    "Options:",
    { "n|name=", "the {NAME} to greet", v => names.Add(v) },
    { "o|output=", "write to {FILE}", v => output = v },
    { "v", "increase verbosity", v => { if (v != null) ++verbosity; } },
    { "h|help", "show this message and exit", v => showHelp = v != null },
};

List<string> extra;
try {
    extra = options.Parse(args);
}
catch (OptionException e) {
    Console.Error.WriteLine($"greet: {e.Message}");
    Console.Error.WriteLine("Try `greet --help' for more information.");
    return 1;
}

if (showHelp) {
    options.WriteOptionDescriptions(Console.Out);
    return 0;
}
```

`Parse` returns the arguments it did not consume.

## Sub-commands

```csharp
var suite = new CommandSet("tool") {
    "usage: tool COMMAND [OPTIONS]+",
    new Command("build", "Build the project") {
        Options = new OptionSet { { "c|configuration=", v => configuration = v } },
        Run = args => Build(args),
    },
};
return suite.Run(args);
```

`tool help` and `tool help build` are provided automatically. For a command without `Options`, help shows its name
and help text.

## Migrating from NDesk.Options or Mono.Options

Replace the package reference and the namespace:

```diff
- using NDesk.Options;
- using Mono.Options;
+ using Optionus;
```

The public API is otherwise unchanged.

## Changes compared to Mono.Options

- Namespace `Optionus`; SDK-style project for `netstandard2.0` and `net10.0`
- **Breaking:** typed values (`int`, `double`, `DateTime`, …) are converted with the invariant culture, so `-r=1.5` means 1.5 on every machine. Mono.Options used the current culture, where `1.5` fails on a machine with a decimal comma (`lt-LT`, `de-DE`, …)
- Response files are closed when parsing fails part-way; previously the file handle stayed open until garbage collection
- `ArgumentSource.GetArgumentsFromFile` opens the file on first enumeration, so an enumerable that is never enumerated does not leak a handle
- A response file that includes itself, directly or indirectly, raises `OptionException` instead of recursing until resources run out (nesting limit: 64)
- A response file that cannot be read (missing, no access, invalid path, read error) raises `OptionException` with the original error as `InnerException`; previously `FileNotFoundException` and similar escaped, so a positional argument such as `@user` crashed a program that catches only `OptionException`
- An option that still waits for its value when `--` arrives raises `OptionException` ("Missing required value") at that point. Previously, with a default handler `<>` registered, the option was dropped without an error
- **Breaking:** the `+`/`-` suffix (`-x+`, `-x-`) applies only to options that take no value. Previously `--count-` on a `count=` option passed `null` (or `0` for `int`); now `-n-` gives `n` the value `-`, and `--count-` is returned as an unprocessed argument
- **Breaking:** a value on an option that takes none (`--force=false`) raises `OptionException` ("Option '--force' does not take a value."). Previously the value was ignored and the option was switched on; use `--force-` to switch it off. The same applies after the suffix: `--force+=false` raises `OptionException`
- **Breaking:** `--` reaches the sub-command: `tool rm -- -f` passes `-f` to `rm` as a plain argument. Previously `CommandSet` removed the `--`, and `rm` parsed `-f` as an option. A `Command` without `Options` receives its arguments without the `--`, as before; a `Command` that has `Options` and overrides `Invoke` sees the `--` in its arguments
- Only the first `--` is removed; later ones are returned as arguments. Previously every `--` was dropped
- A `help` option declared in a nested `CommandSet` shows the help of the command. Previously `tool nested command --help` ran the command
- **Breaking:** a command that declares its own `help` option receives `--help` as its first argument. Previously it came last, so `tool commit --help -m` ran `commit` with `--help` as the value of `-m`; now `-m` raises `OptionException` for the missing value. To pass the text itself, write `-m=--help`
- Commands in a `CommandSet` nested two or more levels deep write to the `Out` and `Error` of the outermost set. Previously they kept the writers of the inner set
- An option value may contain line breaks. Previously `--message=...` with a line break was returned as an unprocessed argument, and a trailing line break was removed
- Response files keep empty quoted arguments (`""`) and accept tabs as separators. Previously `-n "" --force` gave `n` the value `--force`
- Replacing an option in an `OptionSet` by index removes the aliases of the old option
- **Breaking:** `help COMMAND` and `COMMAND --help` do not run a command that has no `Options`; they write its name and help text. Previously the command ran with `--help` as an argument. A command that handles `--help` itself must declare a `help` option in `Options`
- Braces in command names and command help text are written as they are; previously `{x}` was shortened to `x` and a single `}` threw `InvalidOperationException` from `help`
- `CommandSet.GetCompletions` handles a prefix with leading whitespace correctly
- The "Found {0} option values" error message is now passed to the message localizer before formatting, consistent with the other messages
- Binary serialization members of `OptionException` are only compiled for `netstandard2.0` (formatter-based serialization is obsolete on .NET 8+)
- Tests ported from NUnit to xUnit v3

## Building and testing

```
dotnet build
dotnet test
```

Requires the .NET 10 SDK.

## License

MIT. See [LICENSE](LICENSE). The original copyright notices are kept in the source file and in the license.
