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
        private static readonly string[] ValidEffectModes = { "add", "multiply", "power", "set" };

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

            // requirements can point at upgrades in any file, so check them once everything is loaded
            foreach (var definition in loadedDefinitions)
            {
                foreach (var requiredId in definition.Requires)
                {
                    if (!definitionsById.ContainsKey(requiredId))
                    {
                        throw new InvalidOperationException($"upgrade '{definition.Id}' requires unknown upgrade '{requiredId}'");
                    }
                }
            }

            CheckComboGateways(loadedDefinitions);

            Definitions = loadedDefinitions;
        }

        // policy: combo is always the gateway into the next operation level
        // - each level above add is unlocked by exactly one upgrade with "unlocksOperation", and it must change a combo stat
        // - a gateway requires the gateway of the level below it
        // - every other upgrade at a level above add requires that level's gateway (directly or through its requirements)
        private void CheckComboGateways(List<UpgradeDefinition> definitions)
        {
            var gatewaysByTier = new Dictionary<OperationTier, UpgradeDefinition>();

            foreach (var definition in definitions.Where(definition => definition.UnlockedTier.HasValue))
            {
                var tier = definition.UnlockedTier!.Value;

                if (tier == OperationTier.Add)
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' cannot unlock add, it is always available");
                }

                if (gatewaysByTier.TryGetValue(tier, out var otherGateway))
                {
                    throw new InvalidOperationException($"upgrades '{otherGateway.Id}' and '{definition.Id}' both unlock {tier}");
                }

                var changesCombo = definition.Effects.Any(effect =>
                    StatIds.ComboStats.Contains(effect.Stat, StringComparer.OrdinalIgnoreCase));

                if (!changesCombo)
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' unlocks {tier} but is not a combo upgrade");
                }

                gatewaysByTier[tier] = definition;
            }

            foreach (var definition in definitions)
            {
                var requiredIds = GetAllRequirements(definition);

                // a gateway needs the gateway below it, everything else needs the gateway of its own level
                var neededTier = definition.UnlockedTier.HasValue
                    ? definition.UnlockedTier.Value - 1
                    : definition.Tier;

                if (neededTier == OperationTier.Add)
                {
                    continue;
                }

                if (!gatewaysByTier.TryGetValue(neededTier, out var gateway))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' uses {neededTier} but no combo upgrade unlocks it");
                }

                if (!requiredIds.Contains(gateway.Id))
                {
                    throw new InvalidOperationException(
                        $"upgrade '{definition.Id}' uses {neededTier}, so it has to require '{gateway.Id}' (combo unlocks {neededTier} first)");
                }
            }
        }

        // every upgrade this one needs, following requirements of requirements
        private HashSet<string> GetAllRequirements(UpgradeDefinition definition)
        {
            var requiredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toVisit = new Stack<string>(definition.Requires);

            while (toVisit.Count > 0)
            {
                var requiredId = toVisit.Pop();

                if (!requiredIds.Add(requiredId))
                {
                    continue;
                }

                foreach (var nextId in definitionsById[requiredId].Requires)
                {
                    toVisit.Push(nextId);
                }
            }

            return requiredIds;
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

                if (!StatCalculator.ValidTransforms.Contains(effect.Transform.ToLowerInvariant()))
                {
                    throw new InvalidOperationException($"upgrade '{definition.Id}' has an unknown transform '{effect.Transform}'");
                }
            }

            // the operation level is the highest of the declared one and every effect's mode
            var tier = string.IsNullOrWhiteSpace(definition.Operation)
                ? OperationTier.Add
                : OperationTiers.Parse(definition.Operation, definition.Id);

            foreach (var effect in definition.Effects)
            {
                var effectTier = OperationTiers.FromEffectMode(effect.Mode);
                if (effectTier > tier)
                {
                    tier = effectTier;
                }
            }

            definition.Tier = tier;

            if (!string.IsNullOrWhiteSpace(definition.UnlocksOperation))
            {
                definition.UnlockedTier = OperationTiers.Parse(definition.UnlocksOperation, definition.Id);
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
