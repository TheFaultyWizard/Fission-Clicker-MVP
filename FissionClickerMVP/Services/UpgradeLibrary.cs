using System.Reflection;
using System.Text.Json;
using FissionClickerMVP.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace FissionClickerMVP.Services
{
    // loads every .json file in the upgrades folder, and wires up handlers and scripts
    // it throws on startup if something is wrong so mistakes are loud
    public class UpgradeLibrary
    {
        private static readonly string[] ValidEffectModes = { "add", "multiply", "set" };

        private readonly Dictionary<string, UpgradeDefinition> definitionsById =
            new Dictionary<string, UpgradeDefinition>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<UpgradeDefinition> Definitions { get; }

        public UpgradeLibrary(IWebHostEnvironment environment)
        {
            var upgradesFolderPath = Path.Combine(environment.ContentRootPath, "Upgrades");
            var handlersById = DiscoverHandlers();
            var loadedDefinitions = new List<UpgradeDefinition>();

            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            jsonOptions.Converters.Add(new BigDoubleJsonConverter());

            var jsonFilePaths = Directory.GetFiles(upgradesFolderPath, "*.json")
                .OrderBy(filePath => filePath, StringComparer.OrdinalIgnoreCase);

            foreach (var jsonFilePath in jsonFilePaths)
            {
                var fileText = File.ReadAllText(jsonFilePath);
                var definitionsInFile = JsonSerializer.Deserialize<List<UpgradeDefinition>>(fileText, jsonOptions);

                if (definitionsInFile == null)
                {
                    continue;
                }

                foreach (var definition in definitionsInFile)
                {
                    FinalizeDefinition(definition, handlersById, Path.GetFileName(jsonFilePath));

                    if (definitionsById.ContainsKey(definition.Id))
                    {
                        throw new InvalidOperationException($"duplicate upgrade id '{definition.Id}'");
                    }

                    definitionsById[definition.Id] = definition;
                    loadedDefinitions.Add(definition);
                }
            }

            Definitions = loadedDefinitions;
        }

        public UpgradeDefinition? Find(string upgradeId)
        {
            return definitionsById.TryGetValue(upgradeId, out var definition) ? definition : null;
        }

        private static Dictionary<string, IUpgradeHandler> DiscoverHandlers()
        {
            var handlersById = new Dictionary<string, IUpgradeHandler>(StringComparer.OrdinalIgnoreCase);

            foreach (var handlerType in typeof(UpgradeLibrary).Assembly.GetTypes())
            {
                if (handlerType.IsAbstract || handlerType.IsInterface || !typeof(IUpgradeHandler).IsAssignableFrom(handlerType))
                {
                    continue;
                }

                var handlerAttribute = handlerType.GetCustomAttribute<UpgradeHandlerAttribute>();
                if (handlerAttribute == null)
                {
                    continue;
                }

                handlersById[handlerAttribute.HandlerId] = (IUpgradeHandler)Activator.CreateInstance(handlerType)!;
            }

            return handlersById;
        }

        private static void FinalizeDefinition(
            UpgradeDefinition definition,
            Dictionary<string, IUpgradeHandler> handlersById,
            string sourceFileName)
        {
            if (string.IsNullOrWhiteSpace(definition.Id))
            {
                throw new InvalidOperationException($"an upgrade in {sourceFileName} has no id");
            }

            foreach (var costEntry in definition.Costs)
            {
                if (!Enum.TryParse<Currency>(costEntry.Key, true, out var currency))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' has an unknown currency '{costEntry.Key}'");
                }

                definition.ParsedCosts[currency] = costEntry.Value;
            }

            foreach (var effect in definition.Effects)
            {
                if (string.IsNullOrWhiteSpace(effect.Stat))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' has an effect with no stat");
                }

                if (!ValidEffectModes.Contains(effect.Mode.ToLowerInvariant()))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' has an unknown effect mode '{effect.Mode}'");
                }
            }

            if (!string.IsNullOrWhiteSpace(definition.Handler))
            {
                if (!handlersById.TryGetValue(definition.Handler, out var handler))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' wants handler '{definition.Handler}' but no class has that [UpgradeHandler] id");
                }

                definition.ResolvedHandler = handler;
            }

            if (definition.Script != null && definition.Script.Count > 0)
            {
                definition.CompiledScript = CompileScript(definition);
            }
        }

        private static Action<UpgradeApplyContext> CompileScript(UpgradeDefinition definition)
        {
            var scriptText = string.Join("\n", definition.Script!);

            var scriptOptions = ScriptOptions.Default
                .AddReferences(typeof(StatBlock).Assembly)
                .AddImports("System", "BreakInfinity", "FissionClickerMVP.Models");

            var script = CSharpScript.Create(scriptText, scriptOptions, typeof(UpgradeApplyContext));

            var compileErrors = script.Compile()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Select(diagnostic => diagnostic.ToString())
                .ToList();

            if (compileErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    $"script for upgrade '{definition.Id}' did not compile: " + string.Join(" | ", compileErrors));
            }

            var scriptRunner = script.CreateDelegate();
            return context => scriptRunner(context).GetAwaiter().GetResult();
        }
    }
}
