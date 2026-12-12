using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Imla.Checker
{
    /// <summary>
    /// Reads one JSON request per line on stdin and writes one JSON answer per line on stdout:
    /// {"id": "...", "text": "..."} gives {"id": "...", "findings": [...]}; {"ping": true} gives {"ready": true, "source": "wikiferheng" | "mezopotamya"}.
    /// </summary>
    public static class Program
    {
        internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static int Main(string[] args)
        {
            var data = ArgValue(args, "--data") ?? Environment.GetEnvironmentVariable("IMLA_DATA_DIR");
            if (string.IsNullOrEmpty(data) || !Directory.Exists(data))
            {
                Console.Error.WriteLine("usage: imla-checker --data <engine/data> [--weqf <folder>] [--rules-off Correction.Iy,... | none]");
                return 2;
            }
            var weqf = ArgValue(args, "--weqf") ?? Environment.GetEnvironmentVariable("IMLA_WEQF_DIR");
            var rulesOff = RulesOff(ArgValue(args, "--rules-off") ?? Environment.GetEnvironmentVariable("IMLA_RULES_OFF"));
            PageChecker checker;
            try
            {
                checker = PageChecker.FromDataDirectory(data, string.IsNullOrEmpty(weqf) ? null : weqf, rulesOff);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine("imla-checker: " + e.Message);
                return 2;
            }
            var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            string? line;
            while ((line = stdin.ReadLine()) != null)
            {
                if (line.Length == 0)
                {
                    continue;
                }
                stdout.WriteLine(Handle(checker, line));
            }
            return 0;
        }

        /// <summary>The answer line for one request line; errors are answered, not thrown.</summary>
        internal static string Handle(PageChecker checker, string line)
        {
            Request? request;
            try
            {
                request = JsonSerializer.Deserialize<Request>(line, Json);
            }
            catch (JsonException e)
            {
                return JsonSerializer.Serialize(new { error = "bad-json: " + e.Message }, Json);
            }
            if (request == null)
            {
                return JsonSerializer.Serialize(new { error = "empty" }, Json);
            }
            if (request.Ping)
            {
                return JsonSerializer.Serialize(new { ready = true, source = checker.SourceId }, Json);
            }
            var findings = checker.Check(request.Text ?? string.Empty).ToList();
            return JsonSerializer.Serialize(new Answer(request.Id, findings), Json);
        }

        /// <summary>Correction rules turned off when none are given: the -îy- spelling (partiyê) is left alone.</summary>
        internal static readonly string[] DefaultRulesOff = { "Correction.Iy" };

        /// <summary>The rules to turn off: the default when no value is given, none for "none".</summary>
        internal static string[] RulesOff(string? value)
        {
            if (value == null)
            {
                return DefaultRulesOff;
            }
            return value.Trim() == "none" ? Array.Empty<string>() : value.Split(',');
        }

        private static string? ArgValue(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        internal sealed record Request(string? Id, string? Text, bool Ping);

        internal sealed record Answer(string? Id, System.Collections.Generic.IReadOnlyList<Finding> Findings);
    }
}
