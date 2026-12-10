using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OrderedWork.Core;
using OrderedWork.Config;
using OrderedWork.Jobs;

namespace OrderedWork.Tests
{
    internal static class Program
    {
        private static int failures;

        private static int Main()
        {
            Run("NormalizeOrder appends all when order is empty", TestEmptyOrderAppendsAll);
            Run("NormalizeOrder keeps custom order first", TestCustomOrderWins);
            Run("NormalizeOrder drops unknown ids and duplicates", TestUnknownAndDuplicates);
            Run("BuildRanks assigns dense 1..N without gaps", TestDenseRanks);
            Run("BuildRanks appends missing available ids", TestMissingAppended);
            Run("BuildRanks handles empty available", TestEmptyAvailable);
            Run("NormalizeOrder tolerates null inputs", TestNullInputs);
            Run("RecommendationScorePolicy handles no relevant skill", TestScoreNoSkill);
            Run("RecommendationScorePolicy handles None", TestScoreNone);
            Run("RecommendationScorePolicy applies Minor weights", TestScoreMinor);
            Run("RecommendationScorePolicy applies Major weights", TestScoreMajor);
            Run("RecommendationScorePolicy respects min level", TestScoreMinLevel);
            Run("RecommendationScorePolicy supports negative weights", TestScoreNegative);
            Run("RecommendationScorePolicy disables level-zero passion", TestScoreLevelZeroDisabled);
            Run("RecommendationScorePolicy lets a bad slow passion grow", TestScoreBadSlowPassion);
            Run("HourFocusStack prepends focus without replacing base", TestFocusPrepends);
            Run("HourFocusStack falls back to next available focus", TestFocusFallback);
            Run("HourFocusStack keeps base when all focus is unavailable", TestFocusAllUnavailable);
            Run("HourFocusStack ignores focus outside base order", TestFocusOutsideBase);
            Run("HourFocusStack normalizes max three and deduplicates", TestFocusNormalize);
            Run("HourFocusStack leaves base order unchanged", TestFocusBaseUnchanged);
            Run("AtomicJsonRecordStore roundtrips and backs up", TestAtomicStoreRoundtrip);
            Run("AtomicJsonRecordStore rejects unsupported schema", TestAtomicStoreSchema);
            Run("Profile normalize drops null, empty and duplicate givers", TestProfileNormalize);
            Run("Profile clone rebuilds an independent reference copy", TestProfileClone);
            Run("Profile create split moves selected givers", TestProfileCreateSplit);
            Run("Profile reconcile restores merge ownership", TestProfileRevertMerge);
            Run("Profile reconcile restores order sequence", TestProfileRevertOrder);
            Run("Apparel slot key includes body, group and layer", TestApparelSlotKeyIdentity);
            Run("Apparel footprint normalizes and deduplicates cells", TestApparelFootprintNormalize);
            Run("Cell rule normalizes alternatives by local priority", TestCellRuleNormalize);
            Run("Equipment set normalizes cells and inventory", TestEquipmentSetNormalize);
            Run("Equipment set builds one execution order", TestEquipmentSetExecutionOrder);
            Run("Equipment set moves execution entries", TestEquipmentSetMovesExecutionEntry);
            Run("Equipment set moves inventory execution entries", TestEquipmentSetMovesInventoryEntry);
            Run("Equipment set editing adds every footprint cell", TestEquipmentSetEditingAddsFootprint);
            Run("Equipment set editing removes every footprint cell", TestEquipmentSetEditingRemovesFootprint);
            Run("Equipment set editing moves local priority", TestEquipmentSetEditingMovesAlternative);
            Run("Equipment set editing moves a cell execution entry", TestEquipmentSetEditingMovesExecutionCell);
            Run("Equipment set editing removes target and matching items", TestEquipmentSetEditingRemovesSharedCells);
            Run("Equipment set editing groups by primary apparel", TestEquipmentSetEditingGroupsByPrimary);
            Run("Equipment set editing moves weapon alternatives", TestEquipmentSetEditingMovesWeaponAlternative);
            Run("Equipment set editing detects an already grouped set", TestEquipmentSetEditingDetectsGroupedByPrimary);
            Run("Equipment set editing moves execution groups", TestEquipmentSetEditingMovesExecutionGroup);
            Run("Equipment resolver keeps mandatory over lower sets", TestEquipmentResolverMandatoryWins);
            Run("Equipment resolver honors execution order for compatibility", TestEquipmentResolverExecutionOrderRules);
            Run("Equipment resolver falls back after an incompatible alternative", TestEquipmentResolverFallbackAfterIncompatible);
            Run("Equipment resolver enforces yellow reservations by order", TestEquipmentResolverYellowReservationOrder);
            Run("Equipment resolver keeps blue under a later conflict", TestEquipmentResolverKeepsBlueUnderLaterConflict);
            Run("Equipment resolver reuses a hole cell when a later piece fits", TestEquipmentResolverHoleCellCanBeOccupiedLater);
            Run("Equipment resolver turns a hole cell yellow when later reserved", TestEquipmentResolverHoleCellCanBeReservedLater);
            Run("Equipment resolver does not paint yellow for a blue fallback", TestEquipmentResolverFallbackDoesNotPaintYellow);
            Run("Equipment plan analysis reports holes and piece colors", TestEquipmentPlanAnalysisHolesAndPieces);
            Run("Equipment plan analysis unions active sets", TestEquipmentPlanAnalysisMultipleSets);
            Run("Equipment tag status reports complete, contributing and inactive", TestEquipmentTagStatus);
            Run("Equipment tag status does not inherit coverage from a higher tag", TestEquipmentTagStatusHigherLayer);
            Run("Equipment tag status shares an identical selected piece", TestEquipmentTagSharedCoverage);
            Run("Equipment primary status follows the equipped weapon", TestEquipmentPrimaryCoverageActual);
            Run("Equipment tag status reports pending until the piece is worn", TestEquipmentTagPending);
            Run("Equipment tag status ignores foreign plan selections", TestEquipmentTagForeignSelection);
            Run("Equipment emergency pending is paused outside draft", TestEquipmentTagEmergencyPaused);
            Run("Equipment inventory plan reports demand and missing stock", TestEquipmentInventoryPlanMath);
            Run("Equipment inventory plan treats an equipped copy as available", TestEquipmentInventoryPlanEquipped);
            Run("Equipment candidate evaluation previews available pieces", TestEquipmentCandidateEvaluation);
            Run("Equipment resolver allows the same apparel in different sets", TestEquipmentResolverDuplicateAcrossSets);
            Run("Equipment resolver lets WorkType replace Principal", TestEquipmentResolverWorkTypeWins);
            Run("Equipment resolver claims multi-cell footprints", TestEquipmentResolverMultiCell);
            Run("Equipment resolver unions inventory and overflows primary", TestEquipmentResolverInventory);
            Run("Equipment resolver applies pawn inventory adjustments", TestEquipmentResolverInventoryOverride);
            Run("Equipment inventory order preserves saved positions", TestEquipmentInventoryOrder);
            Run("Equipment resolver keeps ordered primary alternatives", TestEquipmentResolverPrimaryAlternatives);
            Run("Equipment resolver keeps tag primary demand under force", TestEquipmentForcedPrimaryKeepsTagInventory);
            Run("Equipment resolver leaves untagged forced primary as ghost", TestEquipmentUntaggedForcedPrimary);
            Run("Equipment resolver sums duplicate primary tags", TestEquipmentDuplicatePrimaryTags);
            Run("Equipment resolver preserves forced cells", TestEquipmentResolverForced);
            Run("Equipment resolver reports mandatory coverage", TestEquipmentResolverMandatoryCoverage);
            Run("Equipment resolver repairs unavailable apparel with the next alternative", TestEquipmentResolverCoverageRepair);
            Run("Equipment resolver reports unavailable mandatory coverage", TestEquipmentResolverCoverageUnavailable);
            Run("Equipment resolver falls back to Principal", TestEquipmentResolverPrincipalFallback);
            Run("Equipment set JSON store roundtrips and deletes", TestEquipmentSetJsonStoreRoundtrip);
            Run("Equipment set JSON store upgrades schema 1", TestEquipmentSetJsonStoreLoadsSchemaOne);
            Run("Equipment set naming picks a unique default", TestEquipmentSetNamingUnique);
            Run("Equipment view layout keeps slot identity through rename and reorder", TestEquipmentViewLayout);
            Run("Equipment assignment rules normalize ids and override keys", TestEquipmentAssignmentRules);
            Run("Equipment pre-work allowlist excludes forced, utility and emergency jobs", TestEquipmentPreWorkRules);
            Run("Equipment editor context starts empty", TestEquipmentEditorContextStartsEmpty);
            Run("Equipment editor context cell selection clears weapon and inventory", TestEquipmentEditorContextCellClearsPickers);
            Run("Equipment editor context keeps modes exclusive", TestEquipmentEditorContextModesExclusive);
            Run("Equipment editor context toggles and reset", TestEquipmentEditorContextTogglesAndReset);
            Run("Equipment weight sums effective apparel and inventory", TestEquipmentWeightCalculatorSumsExpectedGear);
            Run("Equipment weight ignores unknown defs and null sets", TestEquipmentWeightCalculatorIgnoresUnknown);
            Run("Equipment job def store flags follow the _Store suffix", TestEquipmentJobDefStoreFlags);

            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL " + name + ": " + ex.Message);
            }
        }

        private static void TestEmptyOrderAppendsAll()
        {
            List<string> result = DenseRank.NormalizeOrder(Array.Empty<string>(), new[] { "Doctor", "Cook", "Haul" });
            AssertSequence(new[] { "Doctor", "Cook", "Haul" }, result);
        }

        private static void TestCustomOrderWins()
        {
            List<string> result = DenseRank.NormalizeOrder(new[] { "Haul", "Doctor" }, new[] { "Doctor", "Cook", "Haul" });
            AssertSequence(new[] { "Haul", "Doctor", "Cook" }, result);
        }

        private static void TestUnknownAndDuplicates()
        {
            List<string> result = DenseRank.NormalizeOrder(
                new[] { "Doctor", "Missing", "Doctor", "Cook" },
                new[] { "Doctor", "Cook" });
            AssertSequence(new[] { "Doctor", "Cook" }, result);
        }

        private static void TestDenseRanks()
        {
            Dictionary<string, int> ranks = DenseRank.BuildRanks(
                new[] { "Cook", "Doctor" },
                new[] { "Doctor", "Cook", "Haul" });
            AssertEqual(1, ranks["Cook"]);
            AssertEqual(2, ranks["Doctor"]);
            AssertEqual(3, ranks["Haul"]);
            AssertEqual(3, ranks.Count);
        }

        private static void TestMissingAppended()
        {
            Dictionary<string, int> ranks = DenseRank.BuildRanks(
                new[] { "Doctor" },
                new[] { "Doctor", "Cook", "Haul" });
            AssertEqual(1, ranks["Doctor"]);
            AssertEqual(2, ranks["Cook"]);
            AssertEqual(3, ranks["Haul"]);
        }

        private static void TestEmptyAvailable()
        {
            Dictionary<string, int> ranks = DenseRank.BuildRanks(new[] { "Doctor" }, Array.Empty<string>());
            AssertEqual(0, ranks.Count);
        }

        private static void TestNullInputs()
        {
            List<string> result = DenseRank.NormalizeOrder(null, null);
            AssertEqual(0, result.Count);
        }

        private static void TestScoreNoSkill()
        {
            AssertEqual(0, RecommendationScorePolicy.Score(-1, false, -3, 0, 0, true));
        }

        private static void TestScoreNone()
        {
            AssertEqual(-3, RecommendationScorePolicy.Score(0, false, -3, 0, 0, true));
            AssertEqual(6, RecommendationScorePolicy.Score(3, false, -3, 0, 0, true));
        }

        private static void TestScoreMinor()
        {
            AssertEqual(1, RecommendationScorePolicy.Score(0, true, 1, 2, 0, true));
            AssertEqual(4, RecommendationScorePolicy.Score(1, true, 1, 2, 0, true));
            AssertEqual(6, RecommendationScorePolicy.Score(2, true, 1, 2, 0, true));
        }

        private static void TestScoreMajor()
        {
            AssertEqual(3, RecommendationScorePolicy.Score(0, true, 3, 4, 0, true));
            AssertEqual(10, RecommendationScorePolicy.Score(3, true, 3, 4, 0, true));
        }

        private static void TestScoreMinLevel()
        {
            AssertEqual(-3, RecommendationScorePolicy.Score(0, true, 5, 6, 5, true));
            AssertEqual(8, RecommendationScorePolicy.Score(4, true, 5, 6, 5, true));
            AssertEqual(16, RecommendationScorePolicy.Score(5, true, 5, 6, 5, true));
        }

        private static void TestScoreNegative()
        {
            AssertEqual(-5, RecommendationScorePolicy.Score(0, true, -5, -2, 0, true));
            AssertEqual(0, RecommendationScorePolicy.Score(1, true, -5, -2, 0, true));
        }

        private static void TestScoreLevelZeroDisabled()
        {
            AssertEqual(-3, RecommendationScorePolicy.Score(0, true, 3, 4, 0, false));
            AssertEqual(10, RecommendationScorePolicy.Score(3, true, 3, 4, 0, false));
        }

        private static void TestScoreBadSlowPassion()
        {
            AssertEqual(-4, RecommendationScorePolicy.Score(0, true, -4, 1, 0, true));
            AssertEqual(21, RecommendationScorePolicy.Score(10, true, -4, 1, 0, true));
            AssertEqual(20, RecommendationScorePolicy.Score(10, false, -3, 0, 0, true));
        }

        private static void TestProfileNormalize()
        {
            WorkConfigProfile profile = new WorkConfigProfile();
            profile.WorkTypes["A"] = new WorkTypeConfig
            {
                Givers = new List<GiverConfig>
                {
                    null,
                    new GiverConfig { DefName = "G", Order = 2 },
                    new GiverConfig { DefName = "G", Order = 0 },
                    new GiverConfig { DefName = "" }
                }
            };
            WorkConfigProfileService.Normalize(profile);
            AssertEqual(1, profile.WorkTypes["A"].Givers.Count);
            Assert(profile.WorkTypes["A"].Givers[0].DefName == "G", "normalized giver name");
        }

        private static void TestProfileClone()
        {
            WorkConfigProfile source = new WorkConfigProfile
            {
                Profile = "reference",
                WorkTypes =
                {
                    ["A"] = new WorkTypeConfig
                    {
                        Label = "A",
                        Givers = new List<GiverConfig> { new GiverConfig { DefName = "G", Order = 0 } }
                    }
                }
            };
            WorkConfigProfile clone = WorkConfigProfileService.CloneForProfile(source, "active");
            Assert(clone.Profile == "active", "clone profile name");
            Assert(clone.WorkTypes["A"].Givers[0].DefName == "G", "clone giver");
            clone.WorkTypes["A"].Givers[0].DefName = "Changed";
            Assert(source.WorkTypes["A"].Givers[0].DefName == "G", "clone is independent");
        }
        private static void TestProfileCreateSplit()
        {
            WorkConfigProfile profile = new WorkConfigProfile();
            profile.WorkTypes["Origin"] = new WorkTypeConfig
            {
                Givers = new List<GiverConfig>
                {
                    new GiverConfig { DefName = "G", Order = 0 },
                    new GiverConfig { DefName = "H", Order = 1 }
                }
            };
            WorkTypeConfig split;
            Assert(WorkConfigReconciler.CreateSplit(profile, "Origin", "OrderedWork_New", new[] { "G" },
                "New", "new", "", "test", out split), "split reports mutation");
            Assert(split != null && split.Base == "Origin", "split base");
            AssertSequence(new[] { "G" }, split.Givers.Select(g => g.DefName).ToList());
            AssertSequence(new[] { "H" }, profile.WorkTypes["Origin"].Givers.Select(g => g.DefName).ToList());
        }
        private static void TestProfileRevertMerge()
        {
            WorkConfigProfile reference = new WorkConfigProfile();
            reference.WorkTypes["Target"] = new WorkTypeConfig { Givers = new List<GiverConfig> { new GiverConfig { DefName = "G", Order = 0 } } };
            reference.WorkTypes["Origin"] = new WorkTypeConfig { Givers = new List<GiverConfig> { new GiverConfig { DefName = "H", Order = 0 } } };

            WorkConfigProfile profile = new WorkConfigProfile();
            profile.WorkTypes["Target"] = new WorkTypeConfig
            {
                Givers = new List<GiverConfig>
                {
                    new GiverConfig { DefName = "G", Order = 0 },
                    new GiverConfig { DefName = "H", Order = 1 }
                }
            };
            profile.WorkTypes["Origin"] = new WorkTypeConfig { Givers = new List<GiverConfig>() };

            Assert(WorkConfigReconciler.RevertMerge(profile, reference, "Target"), "merge revert reports mutation");
            AssertSequence(new[] { "G" }, profile.WorkTypes["Target"].Givers.Select(g => g.DefName).ToList());
            AssertSequence(new[] { "H" }, profile.WorkTypes["Origin"].Givers.Select(g => g.DefName).ToList());
        }

        private static void TestProfileRevertOrder()
        {
            WorkConfigProfile reference = new WorkConfigProfile();
            reference.WorkTypes["A"] = new WorkTypeConfig
            {
                Givers = new List<GiverConfig>
                {
                    new GiverConfig { DefName = "Second", Order = 0 },
                    new GiverConfig { DefName = "First", Order = 1 }
                }
            };
            WorkConfigProfile profile = new WorkConfigProfile();
            profile.WorkTypes["A"] = new WorkTypeConfig
            {
                Givers = new List<GiverConfig>
                {
                    new GiverConfig { DefName = "First", Order = 0 },
                    new GiverConfig { DefName = "Second", Order = 1 }
                }
            };

            Assert(WorkConfigReconciler.RevertOrder(profile, reference, "A"), "order revert reports mutation");
            AssertSequence(new[] { "Second", "First" }, profile.WorkTypes["A"].Givers.Select(g => g.DefName).ToList());
        }        private sealed class AtomicTestRecord
        {
            public int SchemaVersion { get; set; } = 1;
            public string Id { get; set; } = "";
            public string Name { get; set; } = "";
        }

        private static void TestAtomicStoreRoundtrip()
        {
            string root = Path.Combine(Path.GetTempPath(), "orderedwork-store-" + Guid.NewGuid().ToString("N"));
            try
            {
                AtomicJsonRecordStore<AtomicTestRecord> store = new AtomicJsonRecordStore<AtomicTestRecord>(
                    root,
                    value => value.SchemaVersion,
                    1,
                    1,
                    value => value.Name = value.Name ?? "",
                    null,
                    null,
                    value => value.Id,
                    value => AtomicJsonRecordStore<AtomicTestRecord>.SanitizeFileName(value, "record", false),
                    value => value.Name,
                    false,
                    null,
                    null);

                AtomicTestRecord record = new AtomicTestRecord { Id = "one", Name = "Alpha" };
                Assert(store.Save(record), "save first record");
                Assert(File.Exists(Path.Combine(root, "one.json")), "record file exists");
                record.Name = "Beta";
                Assert(store.Save(record), "save second record");
                Assert(File.Exists(Path.Combine(root, "one.json.bak")), "backup exists");
                AtomicTestRecord loaded = store.TryLoadById("one");
                Assert(loaded != null && loaded.Name == "Beta", "roundtrip");
                File.WriteAllText(Path.Combine(root, "one.json"), "{ corrupt");
                loaded = store.TryLoadById("one");
                Assert(loaded != null && loaded.Name == "Alpha", "backup fallback");
                Assert(File.ReadAllText(Path.Combine(root, "one.json")).Contains("Alpha"), "main repaired from backup");
                Assert(store.LoadAll().Count == 1, "load all");
                Assert(store.Delete("one"), "delete");
                Assert(!File.Exists(Path.Combine(root, "one.json")), "delete removes file");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static void TestAtomicStoreSchema()
        {
            string root = Path.Combine(Path.GetTempPath(), "orderedwork-store-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "bad.json"),
                    "{\"SchemaVersion\":2,\"Id\":\"bad\",\"Name\":\"bad\"}");
                AtomicJsonRecordStore<AtomicTestRecord> store = new AtomicJsonRecordStore<AtomicTestRecord>(
                    root,
                    value => value.SchemaVersion,
                    1,
                    1,
                    null,
                    null,
                    null,
                    value => value.Id,
                    value => value,
                    value => value.Name,
                    false,
                    null,
                    null);
                Assert(store.TryLoadById("bad") == null, "unsupported schema rejected");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }
        private static void TestFocusPrepends()
        {
            List<string> effective = HourFocusStack.BuildEffectiveOrder(
                new[] { "Hunter", "Doctor", "Cook", "Fish" },
                new[] { "Fish", "Cook" });
            AssertSequence(new[] { "Fish", "Cook", "Hunter", "Doctor" }, effective);
        }

        private static void TestFocusFallback()
        {
            List<string> effective = HourFocusStack.BuildEffectiveOrder(
                new[] { "Hunter", "Doctor", "Cook", "Fish" },
                new[] { "Fish", "Cook" },
                id => id != "Fish");
            AssertSequence(new[] { "Cook", "Hunter", "Doctor" }, effective);
        }

        private static void TestFocusAllUnavailable()
        {
            List<string> effective = HourFocusStack.BuildEffectiveOrder(
                new[] { "Hunter", "Doctor" },
                new[] { "Fish", "Cook" },
                id => id == "Hunter" || id == "Doctor");
            AssertSequence(new[] { "Hunter", "Doctor" }, effective);
        }

        private static void TestFocusOutsideBase()
        {
            List<string> effective = HourFocusStack.BuildEffectiveOrder(
                new[] { "Hunter", "Doctor" },
                new[] { "Artist" });
            AssertSequence(new[] { "Hunter", "Doctor" }, effective);
        }

        private static void TestFocusNormalize()
        {
            List<string> focus = HourFocusStack.NormalizeFocus(new[] { "Fish", "Cook", "Fish", "Doctor", "Mine" });
            AssertSequence(new[] { "Fish", "Cook", "Doctor" }, focus);
        }

        private static void TestFocusBaseUnchanged()
        {
            List<string> baseOrder = new List<string> { "Hunter", "Doctor", "Cook" };
            HourFocusStack.BuildEffectiveOrder(baseOrder, new[] { "Cook" });
            AssertSequence(new[] { "Hunter", "Doctor", "Cook" }, baseOrder);
        }
        private static ApparelSlotKey TorsoShell()
        {
            return new ApparelSlotKey("Human", "Torso", "Shell");
        }

        private static ApparelSlotKey LegsShell()
        {
            return new ApparelSlotKey("Human", "Legs", "Shell");
        }

        private static CellRule Rule(ApparelSlotKey cell, params string[] alternatives)
        {
            return new CellRule
            {
                Cell = cell,
                Alternatives = alternatives
                    .Select((defName, index) => new CellAlternative { DefName = defName, Priority = index })
                    .ToList()
            };
        }

        private static ApparelFootprint Footprint(string defName, params ApparelSlotKey[] cells)
        {
            return new ApparelFootprint { DefName = defName, Cells = cells.ToList() };
        }

        private static ApparelFootprint FootprintWithBlocked(
            string defName,
            IEnumerable<ApparelSlotKey> cells,
            IEnumerable<ApparelSlotKey> blockedCells)
        {
            return new ApparelFootprint
            {
                DefName = defName,
                Cells = cells.ToList(),
                BlockedCells = blockedCells.ToList()
            };
        }

        private static Dictionary<string, ApparelFootprint> Footprints(params ApparelFootprint[] footprints)
        {
            return footprints.ToDictionary(footprint => footprint.DefName, StringComparer.Ordinal);
        }

        private static EquipmentResolutionContext Context(
            IEnumerable<EquipmentSet> sets,
            IEnumerable<string> allowed,
            Dictionary<string, ApparelFootprint> footprints,
            string activeWorkType = null,
            bool emergencyActive = false,
            EquipmentOverrides overrides = null,
            Func<string, bool> isApparelAvailable = null,
            Func<string, string, bool> canWearTogether = null)
        {
            return new EquipmentResolutionContext(
                footprints,
                allowed,
                sets,
                activeWorkType,
                emergencyActive,
                overrides,
                isApparelAvailable,
                canWearTogether);
        }

        private static void TestEquipmentResolverExecutionOrderRules()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(head, "HeadArmor"),
                    Rule(torso, "TorsoArmor")
                },
                ExecutionOrder = new List<EquipmentEntry>
                {
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = torso },
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = head }
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "HeadArmor", "TorsoArmor" },
                Footprints(Footprint("HeadArmor", head), Footprint("TorsoArmor", torso)),
                canWearTogether: (left, right) =>
                    (left == "HeadArmor" && right == "TorsoArmor") ||
                    (left == "TorsoArmor" && right == "HeadArmor")
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell.ContainsKey(torso), "execution order selects torso first");
            Assert(plan.ByCell[torso].DefName == "TorsoArmor", "torso wins by execution order");
            Assert(!plan.ByCell.ContainsKey(head), "blocked head is not selected");
            Assert(plan.CellStates.TryGetValue(head, out EquipmentCellState state), "blocked head cell has a state");
            Assert(state.Kind == EquipmentCellStateKind.Hole, "blocked head is a hole");
            Assert(state.Blocker == "TorsoArmor", "conflict reports the blocker");
        }

        private static void TestEquipmentResolverFallbackAfterIncompatible()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "TorsoArmor"),
                    Rule(head, "HeadBlocked", "HeadOk")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "TorsoArmor", "HeadBlocked", "HeadOk" },
                Footprints(
                    Footprint("TorsoArmor", torso),
                    Footprint("HeadBlocked", head),
                    Footprint("HeadOk", head)),
                canWearTogether: (left, right) =>
                    (left == "HeadBlocked" && right == "TorsoArmor") ||
                    (left == "TorsoArmor" && right == "HeadBlocked")
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "TorsoArmor", "torso selected");
            Assert(plan.ByCell.ContainsKey(head), "head cell covered");
            Assert(plan.ByCell[head].DefName == "HeadOk", "incompatible head falls back to the next alternative");
            AssertEqual(1, plan.ByCell[head].Priority);
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Alternative, "fallback head is a valid alternative");
        }

        private static void TestEquipmentResolverYellowReservationOrder()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey neck = new ApparelSlotKey("Human", "Neck", "Shell");
            EquipmentSet bigFirst = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "Big"),
                    Rule(head, "Small"),
                    Rule(neck, "NeckInvader")
                },
                ExecutionOrder = new List<EquipmentEntry>
                {
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = torso },
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = head },
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = neck }
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { bigFirst },
                new[] { "Big", "Small", "NeckInvader" },
                Footprints(
                    FootprintWithBlocked("Big", new[] { torso }, new[] { head }),
                    Footprint("Small", head),
                    Footprint("NeckInvader", neck, head)),
                canWearTogether: (left, right) => true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "Big", "big piece selected first");
            Assert(!plan.ByCell.ContainsKey(head), "invader cannot take a reserved yellow cell");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Interference,
                "a failed invasion keeps the yellow reservation");
            Assert(plan.CellStates[head].DefName == "Big", "yellow cell keeps its reserving piece");
            Assert(plan.CellStates[neck].Kind == EquipmentCellStateKind.Hole,
                "the invader's other cells become holes");
            Assert(plan.CellStates[neck].Blocker == "Big", "hole cell names the reserving piece");

            EquipmentSet smallFirst = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "Big"), Rule(head, "Small") },
                ExecutionOrder = new List<EquipmentEntry>
                {
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = head },
                    new EquipmentEntry { Kind = EquipmentEntryKind.ApparelCell, Cell = torso }
                }
            };
            EquipmentPlan reversed = EquipmentResolver.Resolve(Context(
                new[] { smallFirst },
                new[] { "Big", "Small" },
                Footprints(
                    FootprintWithBlocked("Big", new[] { torso }, new[] { head }),
                    Footprint("Small", head)),
                canWearTogether: (left, right) => true));

            Assert(reversed.ByCell[head].DefName == "Small", "small piece keeps the cell");
            Assert(!reversed.ByCell.ContainsKey(torso), "big piece loses its own free cell");
            Assert(reversed.CellStates[torso].Kind == EquipmentCellStateKind.Hole, "big piece becomes a hole");
            Assert(reversed.CellStates[torso].Blocker == "Small", "hole cell names the occupant");
        }

        private static void TestEquipmentResolverKeepsBlueUnderLaterConflict()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "TorsoArmor"),
                    Rule(head, "HeadBlocked", "HeadOk"),
                    Rule(legs, "LegsBlocked")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "TorsoArmor", "HeadBlocked", "HeadOk", "LegsBlocked" },
                Footprints(
                    Footprint("TorsoArmor", torso),
                    Footprint("HeadBlocked", head),
                    Footprint("HeadOk", head),
                    Footprint("LegsBlocked", legs, head)),
                canWearTogether: (left, right) =>
                    (left == "TorsoArmor" && (right == "HeadBlocked" || right == "LegsBlocked")) ||
                    (right == "TorsoArmor" && (left == "HeadBlocked" || left == "LegsBlocked"))
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[head].DefName == "HeadOk", "head falls back to the compatible alternative");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Alternative, "fallback head is blue");
            Assert(plan.CellStates[legs].Kind == EquipmentCellStateKind.Hole, "blocked legs are a hole");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Alternative,
                "a later conflict does not overwrite blue");
        }

        private static void TestEquipmentResolverHoleCellCanBeOccupiedLater()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey neck = new ApparelSlotKey("Human", "Neck", "Shell");
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "TorsoArmor"),
                    Rule(head, "HeadBlocked"),
                    Rule(neck, "NeckPiece")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "TorsoArmor", "HeadBlocked", "NeckPiece" },
                Footprints(
                    Footprint("TorsoArmor", torso),
                    Footprint("HeadBlocked", head),
                    Footprint("NeckPiece", neck, head)),
                canWearTogether: (left, right) =>
                    (left == "TorsoArmor" && right == "HeadBlocked") ||
                    (right == "TorsoArmor" && left == "HeadBlocked")
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "TorsoArmor", "torso selected");
            Assert(plan.ByCell.ContainsKey(head), "a later piece may occupy a hole cell");
            Assert(plan.ByCell[head].DefName == "NeckPiece", "later piece takes the hole cell");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Direct, "hole cell becomes green");
            Assert(plan.CellStates[neck].Kind == EquipmentCellStateKind.Direct, "later piece is placed");
        }

        private static void TestEquipmentResolverHoleCellCanBeReservedLater()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "TorsoArmor"),
                    Rule(head, "HeadBlocked"),
                    Rule(legs, "LegsGuard")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "TorsoArmor", "HeadBlocked", "LegsGuard" },
                Footprints(
                    Footprint("TorsoArmor", torso),
                    Footprint("HeadBlocked", head),
                    FootprintWithBlocked("LegsGuard", new[] { legs }, new[] { head })),
                canWearTogether: (left, right) =>
                    (left == "TorsoArmor" && right == "HeadBlocked") ||
                    (right == "TorsoArmor" && left == "HeadBlocked")
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[legs].DefName == "LegsGuard", "legs guard selected");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Interference, "hole cell becomes yellow");
        }

        private static void TestEquipmentResolverFallbackDoesNotPaintYellow()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey neck = new ApparelSlotKey("Human", "Neck", "Shell");
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "TorsoArmor"),
                    Rule(head, "HeadBlocked", "HeadFallback"),
                    Rule(legs, "LegsPiece")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                new[] { "TorsoArmor", "HeadBlocked", "HeadFallback", "LegsPiece" },
                Footprints(
                    Footprint("TorsoArmor", torso),
                    Footprint("HeadBlocked", head),
                    FootprintWithBlocked("HeadFallback", new[] { head }, new[] { neck }),
                    Footprint("LegsPiece", legs, neck)),
                canWearTogether: (left, right) =>
                    (left == "TorsoArmor" && right == "HeadBlocked") ||
                    (right == "TorsoArmor" && left == "HeadBlocked")
                        ? false
                        : true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[head].DefName == "HeadFallback", "fallback selected");
            Assert(plan.CellStates[head].Kind == EquipmentCellStateKind.Alternative, "fallback is blue");
            Assert(!plan.CellStates.ContainsKey(neck), "a blue fallback does not paint yellow");
            Assert(plan.HiddenReservations[neck] == "HeadFallback", "the blue fallback still holds the reservation");
            Assert(!plan.ByCell.ContainsKey(legs), "the hidden reservation still blocks a later piece");
            Assert(plan.CellStates[legs].Kind == EquipmentCellStateKind.Hole, "blocked later piece is a hole");
            Assert(plan.CellStates[legs].Blocker == "HeadFallback", "hole names the fallback");
        }

        private static void TestEquipmentPlanAnalysisHolesAndPieces()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();

            EquipmentSet missing = new EquipmentSet
            {
                Id = "missing",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "Armor"), Rule(legs, "Pants") }
            };
            EquipmentPlan unfilled = new EquipmentPlan();
            unfilled.CellStates[torso] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Direct,
                DefName = "Armor"
            };
            unfilled.Selections.Add(new EquipmentSelection
            {
                DefName = "Armor",
                Priority = 0,
                Cells = new List<ApparelSlotKey> { torso }
            });
            EquipmentPlanAnalysisResult missingResult = EquipmentPlanAnalysis.Analyze(
                missing,
                unfilled,
                Footprints(Footprint("Armor", torso), Footprint("Pants", legs)));

            AssertEqual(1, missingResult.Holes.Count);
            Assert(missingResult.Holes[0].Cell == legs, "missing hole is the legs cell");
            Assert(!missingResult.CanAssemble, "an unfilled rule means the set cannot be assembled");
            Assert(missingResult.PieceStates["Armor"].Color == EquipmentPieceColor.Green, "armor is green");
            Assert(missingResult.PieceStates["Pants"].Color == EquipmentPieceColor.Blue, "unfilled pants are a valid alternative");

            EquipmentSet covered = new EquipmentSet
            {
                Id = "covered",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "Armor"), Rule(legs, "Pants", "Alt") }
            };
            EquipmentPlan filled = new EquipmentPlan();
            filled.CellStates[torso] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Direct,
                DefName = "Armor"
            };
            filled.CellStates[legs] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Alternative,
                DefName = "Alt"
            };
            filled.Selections.Add(new EquipmentSelection
            {
                DefName = "Armor",
                Priority = 0,
                Cells = new List<ApparelSlotKey> { torso }
            });
            filled.Selections.Add(new EquipmentSelection
            {
                DefName = "Alt",
                Priority = 1,
                Cells = new List<ApparelSlotKey> { legs }
            });
            EquipmentPlanAnalysisResult coveredResult = EquipmentPlanAnalysis.Analyze(
                covered,
                filled,
                Footprints(
                    Footprint("Armor", torso),
                    Footprint("Pants", legs),
                    Footprint("Alt", legs)));

            AssertEqual(0, coveredResult.Holes.Count);
            Assert(coveredResult.CanAssemble, "a blue fallback fills the set");
            Assert(coveredResult.PieceStates["Armor"].Color == EquipmentPieceColor.Green, "armor stays green");
            Assert(coveredResult.PieceStates["Alt"].Color == EquipmentPieceColor.Blue, "fallback is blue");
            Assert(coveredResult.PieceStates["Pants"].Color == EquipmentPieceColor.Blue,
                "a fully covered piece is blue");
        }

        private static void TestEquipmentPlanAnalysisMultipleSets()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet first = new EquipmentSet
            {
                Id = "first",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "Armor") }
            };
            EquipmentSet second = new EquipmentSet
            {
                Id = "second",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(legs, "Pants") }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.CellStates[torso] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Direct,
                DefName = "Armor"
            };
            plan.Selections.Add(new EquipmentSelection
            {
                DefName = "Armor",
                Priority = 0,
                Cells = new List<ApparelSlotKey> { torso }
            });

            EquipmentPlanAnalysisResult result = EquipmentPlanAnalysis.Analyze(
                new[] { first, second },
                plan,
                Footprints(Footprint("Armor", torso), Footprint("Pants", legs)));

            AssertEqual(1, result.Holes.Count);
            Assert(result.Holes[0].Cell == legs, "union analysis keeps the second set hole");
            Assert(!result.CanAssemble, "union with a hole is incomplete");
            Assert(result.PieceStates["Armor"].Color == EquipmentPieceColor.Green, "first set piece is green");
            Assert(result.PieceStates["Pants"].Color == EquipmentPieceColor.Blue,
                "unselected set piece is a valid alternative");
        }

        private static void TestEquipmentCandidateEvaluation()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            ApparelSlotKey neck = new ApparelSlotKey("Human", "Neck", "Shell");
            ApparelSlotKey shoulders = new ApparelSlotKey("Human", "Shoulders", "Shell");
            ApparelSlotKey feet = new ApparelSlotKey("Human", "Feet", "Shell");
            ApparelSlotKey arms = new ApparelSlotKey("Human", "Arms", "Shell");

            EquipmentSet set = new EquipmentSet
            {
                Cells = new List<CellRule>
                {
                    Rule(torso, "Armor"),
                    Rule(neck, "Scarf"),
                    Rule(legs, "Pants")
                }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.CellStates[torso] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Direct,
                DefName = "Armor"
            };
            plan.CellStates[neck] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Direct,
                DefName = "Scarf"
            };
            EquipmentSelection armorSelection = new EquipmentSelection
            {
                DefName = "Armor",
                Priority = 0,
                Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentSelection scarfSelection = new EquipmentSelection
            {
                DefName = "Scarf",
                Priority = 0,
                Cells = new List<ApparelSlotKey> { neck }
            };
            plan.Selections.Add(armorSelection);
            plan.Selections.Add(scarfSelection);
            plan.ByCell[torso] = armorSelection;
            plan.ByCell[neck] = scarfSelection;
            plan.HiddenReservations[shoulders] = "BluePiece";
            plan.CellStates[arms] = new EquipmentCellState
            {
                Kind = EquipmentCellStateKind.Interference,
                DefName = "Robe"
            };
            Func<string, string, bool> canWearTogether = (left, right) =>
                (left == "Coat" && right == "Armor") || (right == "Coat" && left == "Armor")
                    ? false
                    : true;

            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Helmet", head), canWearTogether).Color
                == EquipmentCandidateColor.Green, "free cell without rule is primary");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Pants", legs), canWearTogether).Color
                == EquipmentCandidateColor.Blue, "free cell with a rule is a fallback");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Cape", torso), canWearTogether).Color
                == EquipmentCandidateColor.Blue, "covered cell is blue");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Robe", torso, legs), canWearTogether).Color
                == EquipmentCandidateColor.Yellow, "mixed covered/free is blocked");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan,
                FootprintWithBlocked("Collar", new[] { torso }, new[] { neck }), canWearTogether).Color
                == EquipmentCandidateColor.Yellow, "occupied blocked cell is blocked");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan,
                FootprintWithBlocked("Collar", new[] { torso }, new[] { neck }), canWearTogether).Blocker
                == "Scarf", "blocked cell names the occupant");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Coat", torso), canWearTogether).Color
                == EquipmentCandidateColor.Yellow, "incompatible selected piece is blocked");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Coat", torso), canWearTogether).Blocker
                == "Armor", "incompatibility names the piece");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Pauldron", shoulders), canWearTogether).Color
                == EquipmentCandidateColor.Yellow, "hidden fallback reservation is blocked");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Pauldron", shoulders), canWearTogether).Blocker
                == "BluePiece", "hidden reservation names the fallback");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, Footprint("Boots", feet), canWearTogether).Color
                == EquipmentCandidateColor.Green, "free cell without rule is green");
            Assert(EquipmentPlanAnalysis.EvaluateCandidate(set, plan, null, canWearTogether).Color
                == EquipmentCandidateColor.Gray, "missing footprint is gray");
        }

        private static void TestEquipmentResolverMandatoryWins()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "MandatoryArmor") }
            };
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "CasualCoat") }
            };
            EquipmentResolutionContext context = Context(
                new[] { mandatory, principal },
                new[] { "MandatoryArmor", "CasualCoat" },
                Footprints(Footprint("MandatoryArmor", torso), Footprint("CasualCoat", torso)));

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell.ContainsKey(torso), "mandatory cell selected");
            Assert(plan.ByCell[torso].DefName == "MandatoryArmor", "mandatory wins");
            AssertEqual(0, plan.MandatoryUncovered.Count);
        }

        private static void TestEquipmentResolverDuplicateAcrossSets()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "SharedArmor") }
            };
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "SharedArmor") }
            };
            EquipmentResolutionContext context = Context(
                new[] { mandatory, principal },
                new[] { "SharedArmor" },
                Footprints(Footprint("SharedArmor", torso)));

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(1, plan.Selections.Count);
            Assert(plan.ByCell[torso].DefName == "SharedArmor", "shared apparel selected once");
            AssertEqual(0, plan.Conflicts.Count);
        }

        private static void TestEquipmentResolverWorkTypeWins()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet work = new EquipmentSet
            {
                Id = "work",
                Role = EquipmentSetRole.WorkType,
                WorkTypeDefName = "Cook",
                Cells = new List<CellRule> { Rule(torso, "CookApron") }
            };
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "CasualCoat") }
            };
            EquipmentResolutionContext context = Context(
                new[] { principal, work },
                new[] { "CookApron", "CasualCoat" },
                Footprints(Footprint("CookApron", torso), Footprint("CasualCoat", torso)),
                activeWorkType: "Cook");

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "CookApron", "work type replaces principal");
            Assert(plan.ByCell[torso].Source == EquipmentSelectionSource.WorkType, "work source");
        }

        private static void TestEquipmentResolverMultiCell()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    Rule(torso, "Robe"),
                    Rule(legs, "Pants")
                }
            };
            EquipmentResolutionContext context = Context(
                new[] { principal },
                new[] { "Robe", "Pants" },
                Footprints(Footprint("Robe", torso, legs), Footprint("Pants", legs)));

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(1, plan.Selections.Count);
            Assert(plan.ByCell[torso].DefName == "Robe", "robe claims torso");
            Assert(plan.ByCell[legs].DefName == "Robe", "robe claims legs");
        }

        private static void TestEquipmentResolverPrimaryAlternatives()
        {
            EquipmentSet set = new EquipmentSet
            {
                Id = "primary",
                Role = EquipmentSetRole.Principal,
                PrimaryEquipmentAlternatives = new List<string> { "Rifle", "Knife" }
            };
            EquipmentResolutionContext context = Context(
                new[] { set },
                Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>());

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.PrimaryEquipmentDefName == "Rifle", "first alternative is primary");
            AssertEqual(2, plan.PrimaryEquipmentAlternatives.Count);
            Assert(plan.PrimaryEquipmentAlternatives[1] == "Knife", "second alternative is retained");
        }

        private static void TestEquipmentForcedPrimaryKeepsTagInventory()
        {
            EquipmentSet dominant = new EquipmentSet
            {
                Id = "dominant",
                Role = EquipmentSetRole.Mandatory,
                PrimaryEquipmentAlternatives = new List<string> { "Bow" }
            };
            EquipmentSet forcedOwner = new EquipmentSet
            {
                Id = "forced",
                Role = EquipmentSetRole.Principal,
                PrimaryEquipmentAlternatives = new List<string> { "Rifle", "Knife" }
            };
            EquipmentOverrides overrides = new EquipmentOverrides
            {
                PrimaryEquipmentDefName = "Rifle"
            };
            EquipmentResolutionContext context = Context(
                new[] { dominant, forcedOwner },
                Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal),
                overrides: overrides);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.PrimaryEquipmentDefName == "Rifle", "forced primary wins");
            AssertEqual(1, plan.Inventory["Bow"]);
            AssertEqual(1, plan.Inventory["Rifle"]);
        }

        private static void TestEquipmentUntaggedForcedPrimary()
        {
            EquipmentSet dominant = new EquipmentSet
            {
                Id = "dominant",
                Role = EquipmentSetRole.Principal,
                PrimaryEquipmentAlternatives = new List<string> { "Bow" }
            };
            EquipmentOverrides overrides = new EquipmentOverrides
            {
                PrimaryEquipmentDefName = "Rifle"
            };
            EquipmentPlan plan = EquipmentResolver.Resolve(Context(
                new[] { dominant }, Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal),
                overrides: overrides));

            Assert(plan.PrimaryEquipmentDefName == "Rifle", "forced untagged primary wins");
            AssertEqual(1, plan.Inventory["Bow"]);
            Assert(!plan.Inventory.ContainsKey("Rifle"),
                "untagged forced primary has no natural inventory demand");
        }

        private static void TestEquipmentDuplicatePrimaryTags()
        {
            EquipmentSet first = new EquipmentSet
            {
                Id = "first",
                Role = EquipmentSetRole.Mandatory,
                PrimaryEquipmentAlternatives = new List<string> { "Bow" }
            };
            EquipmentSet second = new EquipmentSet
            {
                Id = "second",
                Role = EquipmentSetRole.Principal,
                PrimaryEquipmentAlternatives = new List<string> { "Bow" }
            };
            EquipmentPlan plan = EquipmentResolver.Resolve(Context(
                new[] { first, second }, Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal)));

            AssertEqual(2, plan.Inventory["Bow"]);
        }

        private static void TestEquipmentResolverInventory()
        {
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Order = 1,
                PrimaryEquipmentAlternatives = new List<string> { "Rifle" },
                Inventory = new List<InventoryTarget> { new InventoryTarget { DefName = "Food", Expected = 2 } }
            };
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Order = 2,
                PrimaryEquipmentAlternatives = new List<string> { "Pistol" },
                Inventory = new List<InventoryTarget> { new InventoryTarget { DefName = "Food", Expected = 3 } }
            };
            EquipmentResolutionContext context = Context(
                new[] { principal, mandatory },
                Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal));

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(5, plan.Inventory["Food"]);
            Assert(plan.PrimaryEquipmentDefName == "Rifle", "first primary wins");
            AssertEqual(1, plan.Inventory["Pistol"]);
        }

        private static void TestEquipmentResolverInventoryOverride()
        {
            EquipmentSet set = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Inventory = new List<InventoryTarget>
                {
                    new InventoryTarget { DefName = "Food", Expected = 5 }
                }
            };
            EquipmentOverrides overrides = new EquipmentOverrides();
            overrides.Inventory["Food"] = 2;
            EquipmentResolutionContext context = Context(
                new[] { set },
                Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal),
                overrides: overrides);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(7, plan.Inventory["Food"]);
            AssertEqual(5, plan.InventoryFromSets["Food"]);
            AssertEqual(2, plan.InventoryFromOverrides["Food"]);
            AssertEqual(1, plan.InventoryEntries.Count);
            AssertEqual(5, plan.InventoryEntries[0].FromSets);
            AssertEqual(2, plan.InventoryEntries[0].Delta);
            AssertEqual(7, plan.InventoryEntries[0].Target);

            overrides.Inventory["Food"] = -2;
            context = Context(
                new[] { set },
                Array.Empty<string>(),
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal),
                overrides: overrides);
            plan = EquipmentResolver.Resolve(context);
            AssertEqual(3, plan.Inventory["Food"]);
            AssertEqual(-2, plan.InventoryFromOverrides["Food"]);
        }

        private static void TestEquipmentInventoryOrder()
        {
            List<string> merged = EquipmentInventoryOrder.Merge(
                new[] { "Food", "Meds", "Removed" },
                new[] { "Meds", "Drug" },
                new[] { "Bandage", "Meds" },
                new[] { "Food", "Meds", "Drug", "Bandage" });
            AssertEqual(4, merged.Count);
            Assert(merged[0] == "Food", "saved first position is preserved");
            Assert(merged[1] == "Meds", "saved existing position is preserved");
            Assert(merged[2] == "Drug", "override-only Def is appended before sets");
            Assert(merged[3] == "Bandage", "new set Def is appended last");
            Assert(!merged.Contains("Removed"), "inactive Def is pruned");

            List<string> afterRemoval = EquipmentInventoryOrder.Merge(
                new[] { "Food", "Meds", "Drug", "Bandage" },
                new[] { "Drug" },
                new[] { "Bandage" },
                new[] { "Food", "Drug", "Bandage" });
            Assert(!afterRemoval.Contains("Meds"), "removed Def is pruned");
            Assert(afterRemoval[0] == "Food", "remaining saved positions survive");

            List<InventoryPlanEntry> entries = new List<InventoryPlanEntry>
            {
                new InventoryPlanEntry { DefName = "Food", FromSets = 1 },
                new InventoryPlanEntry { DefName = "Drug", Delta = 1 }
            };
            List<InventoryPlanEntry> ordered = EquipmentInventoryOrder.OrderEntries(
                entries, new[] { "Drug", "Food" });
            Assert(ordered[0].DefName == "Drug", "plan entries follow saved order");
            Assert(ordered[1].DefName == "Food", "plan entries preserve the rest");
        }

        private static void TestEquipmentResolverForced()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "MandatoryArmor") }
            };
            EquipmentOverrides overrides = new EquipmentOverrides();
            overrides.ForcedApparel[torso] = "ForcedCoat";
            EquipmentResolutionContext context = Context(
                new[] { mandatory },
                new[] { "MandatoryArmor", "ForcedCoat" },
                Footprints(Footprint("MandatoryArmor", torso), Footprint("ForcedCoat", torso)),
                overrides: overrides);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "ForcedCoat", "forced wins");
            Assert(plan.ByCell[torso].Source == EquipmentSelectionSource.Forced, "forced source");
            AssertEqual(0, plan.MandatoryUncovered.Count);
        }

        private static void TestEquipmentResolverMandatoryCoverage()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "MissingArmor") }
            };
            EquipmentResolutionContext context = Context(
                new[] { mandatory },
                new[] { "MissingArmor" },
                new Dictionary<string, ApparelFootprint>(StringComparer.Ordinal));

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(1, plan.MandatoryUncovered.Count);
            Assert(plan.MandatoryUncovered[0] == torso, "mandatory cell uncovered");
        }

        private static void TestEquipmentResolverCoverageRepair()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "UnavailableArmor", "FallbackArmor") }
            };
            EquipmentResolutionContext context = Context(
                new[] { mandatory },
                new[] { "UnavailableArmor", "FallbackArmor" },
                Footprints(Footprint("UnavailableArmor", torso), Footprint("FallbackArmor", torso)),
                isApparelAvailable: defName => defName != "UnavailableArmor");

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "FallbackArmor", "next alternative repairs coverage");
            AssertEqual(0, plan.MandatoryUncovered.Count);
            Assert(plan.Conflicts.Any(conflict => conflict.Reason == EquipmentConflictReason.Unavailable
                && conflict.DefName == "UnavailableArmor"), "unavailable alternative reported");
        }

        private static void TestEquipmentResolverCoverageUnavailable()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet mandatory = new EquipmentSet
            {
                Id = "mandatory",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule> { Rule(torso, "UnavailableArmor") }
            };
            EquipmentResolutionContext context = Context(
                new[] { mandatory },
                new[] { "UnavailableArmor" },
                Footprints(Footprint("UnavailableArmor", torso)),
                isApparelAvailable: _ => false);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            AssertEqual(0, plan.Selections.Count);
            AssertEqual(1, plan.MandatoryUncovered.Count);
            Assert(plan.Conflicts.Any(conflict => conflict.Reason == EquipmentConflictReason.Unavailable), "unavailable conflict");
            Assert(plan.Conflicts.Any(conflict => conflict.Reason == EquipmentConflictReason.MandatoryUncovered), "uncovered conflict");
        }

        private static void TestEquipmentResolverPrincipalFallback()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet principal = new EquipmentSet
            {
                Id = "principal",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule> { Rule(torso, "CasualCoat") }
            };
            EquipmentResolutionContext context = Context(
                new[] { principal },
                new[] { "CasualCoat" },
                Footprints(Footprint("CasualCoat", torso)),
                emergencyActive: true);

            EquipmentPlan plan = EquipmentResolver.Resolve(context);

            Assert(plan.ByCell[torso].DefName == "CasualCoat", "principal fallback");
            Assert(plan.ByCell[torso].Source == EquipmentSelectionSource.Principal, "principal source");
        }
        private static void TestApparelSlotKeyIdentity()
        {
            ApparelSlotKey torsoShell = new ApparelSlotKey("Human", "Torso", "Shell");
            ApparelSlotKey same = new ApparelSlotKey("Human", "Torso", "Shell");
            ApparelSlotKey otherLayer = new ApparelSlotKey("Human", "Torso", "Middle");
            ApparelSlotKey otherBody = new ApparelSlotKey("Mech", "Torso", "Shell");

            Assert(torsoShell == same, "slot key equality");
            Assert(torsoShell != otherLayer, "slot key layer differs");
            Assert(torsoShell != otherBody, "slot key body differs");
            Assert(torsoShell.IsValid, "valid slot key");
            Assert(!new ApparelSlotKey("", "Torso", "Shell").IsValid, "invalid slot key");
        }

        private static void TestApparelFootprintNormalize()
        {
            ApparelFootprint footprint = new ApparelFootprint
            {
                DefName = " Robe ",
                Cells = new List<ApparelSlotKey>
                {
                    new ApparelSlotKey("Human", "Torso", "Shell"),
                    new ApparelSlotKey("Human", "Torso", "Shell"),
                    new ApparelSlotKey("", "Torso", "Shell")
                }
            };

            footprint.Normalize();

            Assert(footprint.DefName == "Robe", "footprint def trimmed");
            AssertEqual(1, footprint.Cells.Count);
            Assert(footprint.Cells[0] == new ApparelSlotKey("Human", "Torso", "Shell"), "footprint cell retained");
        }

        private static void TestCellRuleNormalize()
        {
            CellRule rule = new CellRule
            {
                Cell = new ApparelSlotKey("Human", "Torso", "Shell"),
                Alternatives = new List<CellAlternative>
                {
                    null,
                    new CellAlternative { DefName = "Robe", Priority = 2 },
                    new CellAlternative { DefName = "Duster", Priority = 1 },
                    new CellAlternative { DefName = " Robe ", Priority = 0 },
                    new CellAlternative { DefName = "", Priority = 3 }
                }
            };

            rule.Normalize();

            AssertEqual(2, rule.Alternatives.Count);
            AssertSequence(new[] { "Robe", "Duster" }, rule.Alternatives.Select(alternative => alternative.DefName));
            AssertEqual(0, rule.Alternatives[0].Priority);
            AssertEqual(1, rule.Alternatives[1].Priority);
        }

        private static void TestEquipmentSetNormalize()
        {
            ApparelSlotKey torsoShell = new ApparelSlotKey("Human", "Torso", "Shell");
            EquipmentSet set = new EquipmentSet
            {
                Id = "",
                Name = " ",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    null,
                    new CellRule { Cell = torsoShell, Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Robe" } } },
                    new CellRule { Cell = torsoShell, Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Duster" } } },
                    new CellRule { Cell = default, Alternatives = new List<CellAlternative>() }
                },
                Inventory = new List<InventoryTarget>
                {
                    new InventoryTarget { DefName = " Food ", Expected = 5 },
                    new InventoryTarget { DefName = "Food", Expected = 8 },
                    new InventoryTarget { DefName = "", Expected = 1 }
                }
            };

            set.Normalize();

            Assert(!string.IsNullOrEmpty(set.Id), "set id generated");
            Assert(set.Name == "new set", "set default name");
            AssertEqual(1, set.Cells.Count);
            AssertEqual(2, set.Cells[0].Alternatives.Count);
            AssertSequence(new[] { "Robe", "Duster" }, set.Cells[0].Alternatives.Select(alternative => alternative.DefName));
            AssertEqual(1, set.Inventory.Count);
            Assert(set.Inventory[0].DefName == "Food", "inventory trimmed");
            AssertEqual(8, set.Inventory[0].Expected);
        }

        private static void TestEquipmentSetJsonStoreRoundtrip()
        {
            string directory = Path.Combine(Path.GetTempPath(), "OrderedWork-EquipmentSetTests", Guid.NewGuid().ToString("N"));
            try
            {
                EquipmentSetJsonStore store = new EquipmentSetJsonStore(directory);
                ApparelSlotKey torso = TorsoShell();
                EquipmentSet set = new EquipmentSet
                {
                    Name = "Royal",
                    Role = EquipmentSetRole.Mandatory,
                    Order = 1,
                    PrimaryEquipmentAlternatives = new List<string> { "Rifle" },
                    Cells = new List<CellRule> { Rule(torso, "RoyalArmor") },
                    Inventory = new List<InventoryTarget> { new InventoryTarget { DefName = "Food", Expected = 4 } }
                };

                Assert(store.Save(set), "set saved");
                EquipmentSet loaded = store.TryLoadById(set.Id);
                Assert(loaded != null, "set loaded");
                Assert(loaded.Name == "Royal", "set name roundtrip");
                AssertEqual((int)EquipmentSet.CurrentSchemaVersion, loaded.SchemaVersion);
                Assert(loaded.PrimaryEquipmentAlternatives.Count == 1 && loaded.PrimaryEquipmentAlternatives[0] == "Rifle", "set primary roundtrip");
                AssertEqual(1, loaded.Cells.Count);
                AssertEqual(1, loaded.Inventory.Count);

                Assert(store.Delete(set.Id), "set deleted");
                AssertEqual(0, store.LoadAll().Count);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }
        private static void TestEquipmentSetJsonStoreLoadsSchemaOne()
        {
            string directory = Path.Combine(Path.GetTempPath(), "OrderedWork-EquipmentSetTests", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                EquipmentSetJsonStore store = new EquipmentSetJsonStore(directory);
                string json = "{\n  \"SchemaVersion\": 1,\n  \"Id\": \"legacy\",\n  \"Name\": \"Legacy set\"\n}";
                File.WriteAllText(store.PathFor("legacy"), json);

                EquipmentSet? loaded = store.TryLoadById("legacy");
                Assert(loaded != null, "schema 1 set loads");
                Assert(loaded!.Name == "Legacy set", "schema 1 name kept");
                AssertEqual(1, loaded.SchemaVersion);

                Assert(store.Save(loaded), "schema 1 set saves");
                EquipmentSet? upgraded = store.TryLoadById("legacy");
                Assert(upgraded != null, "upgraded set loads");
                AssertEqual((int)EquipmentSet.CurrentSchemaVersion, upgraded!.SchemaVersion);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        private static void TestEquipmentSetNamingUnique()
        {
            Assert(EquipmentSetNaming.UniqueName("Alpha", Array.Empty<string>()) == "Alpha", "unique base name kept");
            Assert(EquipmentSetNaming.UniqueName("Alpha", new[] { "Alpha" }) == "Alpha 2", "duplicate gets suffix 2");
            Assert(EquipmentSetNaming.UniqueName("Alpha", new[] { "alpha", "Alpha 2" }) == "Alpha 3",
                "suffix skips case-insensitive matches");
            Assert(EquipmentSetNaming.UniqueName("  ", Array.Empty<string>()) == "Equipment set",
                "blank name gets the fallback");
        }

        private static void TestEquipmentSetMovesExecutionEntry()
        {
            EquipmentSet set = new EquipmentSet
            {
                PrimaryEquipmentAlternatives = new List<string> { "Rifle" },
                Cells = new List<CellRule> { Rule(TorsoShell(), "Duster") }
            };
            set.Normalize();
            string weaponKey = set.ExecutionOrder.First(entry => entry.Kind == EquipmentEntryKind.Weapon).Key;
            Assert(EquipmentSetEditing.MoveExecutionEntry(set, weaponKey, 0), "move execution entry");
            Assert(set.ExecutionOrder[0].Kind == EquipmentEntryKind.Weapon, "weapon moved first");
            Assert(!EquipmentSetEditing.MoveExecutionEntry(set, weaponKey, 0), "same entry position is no-op");
        }

        private static void TestEquipmentSetMovesInventoryEntry()
        {
            EquipmentSet set = new EquipmentSet
            {
                Inventory = new List<InventoryTarget>
                {
                    new InventoryTarget { DefName = "Food", Expected = 1 },
                    new InventoryTarget { DefName = "Drug", Expected = 1 }
                },
                ExecutionOrder = new List<EquipmentEntry>
                {
                    new EquipmentEntry { Kind = EquipmentEntryKind.InventoryItem, DefName = "Food" },
                    new EquipmentEntry { Kind = EquipmentEntryKind.InventoryItem, DefName = "Drug" }
                }
            };
            string foodKey = set.ExecutionOrder[0].Key;

            Assert(EquipmentSetEditing.MoveExecutionEntry(set, foodKey, 1),
                "move inventory execution entry");
            Assert(set.ExecutionOrder[0].DefName == "Drug", "target card/list order follows execution");
            Assert(set.ExecutionOrder[1].DefName == "Food", "dragged inventory entry keeps its identity");
        }

        private static void TestEquipmentSetEditingAddsFootprint()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet();
            ApparelFootprint footprint = Footprint("Robe", torso, legs);

            Assert(EquipmentSetEditing.AddByFootprint(set, footprint), "add changes set");
            AssertEqual(2, set.Cells.Count);
            Assert(set.Cells.All(rule => rule.Alternatives.Count == 1 && rule.Alternatives[0].DefName == "Robe"), "robe added to each cell");
            Assert(!EquipmentSetEditing.AddByFootprint(set, footprint), "duplicate add is a no-op");
            AssertEqual(2, set.Cells.Count);
        }

        private static void TestEquipmentSetEditingRemovesSharedCells()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet();
            set.Cells.Add(new CellRule
            {
                Cell = torso,
                Alternatives = new List<CellAlternative>
                {
                    new CellAlternative { DefName = "Duster", Priority = 0 },
                    new CellAlternative { DefName = "Parka", Priority = 1 }
                }
            });
            set.Cells.Add(new CellRule
            {
                Cell = legs,
                Alternatives = new List<CellAlternative>
                {
                    new CellAlternative { DefName = "Duster", Priority = 0 }
                }
            });
            set.Cells.Add(new CellRule
            {
                Cell = new ApparelSlotKey("Human", "Head", "Shell"),
                Alternatives = new List<CellAlternative>
                {
                    new CellAlternative { DefName = "Helmet", Priority = 0 },
                    new CellAlternative { DefName = "Duster", Priority = 1 }
                }
            });

            AssertEqual(2, EquipmentSetEditing.RemoveTargetAndSharedItems(set, torso));
            AssertEqual(1, set.Cells.Count);
            AssertEqual(1, set.Cells[0].Alternatives.Count);
            Assert(set.Cells[0].Alternatives[0].DefName == "Helmet", "non-matching item survives");
        }

        private static void TestEquipmentSetEditingGroupsByPrimary()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet();
            set.Cells.Add(new CellRule
            {
                Cell = torso,
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Duster", Priority = 0 } }
            });
            set.Cells.Add(new CellRule
            {
                Cell = legs,
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Helmet", Priority = 0 } }
            });
            set.Cells.Add(new CellRule
            {
                Cell = new ApparelSlotKey("Human", "Head", "Shell"),
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Duster", Priority = 0 } }
            });

            Assert(EquipmentSetEditing.GroupByPrimary(set), "group changes order");
            Assert(set.Cells[0].Cell == torso && set.Cells[1].Cell == new ApparelSlotKey("Human", "Head", "Shell"), "duster group is stable");
            Assert(set.Cells[2].Cell == legs, "helmet follows");
        }

        private static void TestEquipmentSetEditingMovesWeaponAlternative()
        {
            EquipmentSet set = new EquipmentSet
            {
                PrimaryEquipmentAlternatives = new List<string> { "Rifle", "Knife", "Bow" }
            };
            set.Normalize();

            Assert(EquipmentSetEditing.MovePrimaryAlternative(set, "Bow", 0), "move weapon alternative");
            AssertSequence(new[] { "Bow", "Rifle", "Knife" }, set.PrimaryEquipmentAlternatives);
            Assert(set.PrimaryEquipmentAlternatives[0] == "Bow", "primary follows the move");
            Assert(!EquipmentSetEditing.MovePrimaryAlternative(set, "Bow", 0), "same position is a no-op");
            Assert(!EquipmentSetEditing.MovePrimaryAlternative(set, "Missing", 0), "unknown alternative is a no-op");
        }

        private static void TestEquipmentSetEditingDetectsGroupedByPrimary()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "UpperHead", "Overhead");
            EquipmentSet set = new EquipmentSet();
            set.Cells.Add(new CellRule
            {
                Cell = torso,
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Duster", Priority = 0 } }
            });
            set.Cells.Add(new CellRule
            {
                Cell = legs,
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Helmet", Priority = 0 } }
            });
            set.Cells.Add(new CellRule
            {
                Cell = head,
                Alternatives = new List<CellAlternative> { new CellAlternative { DefName = "Duster", Priority = 0 } }
            });

            Assert(!EquipmentSetEditing.IsGroupedByPrimary(set), "ungrouped order detected");
            Assert(EquipmentSetEditing.GroupByPrimary(set), "group changes cells");
            Assert(EquipmentSetEditing.IsGroupedByPrimary(set), "grouped order detected");
            Assert(!EquipmentSetEditing.GroupByPrimary(set), "second group is a no-op");
        }

        private static void TestEquipmentSetEditingMovesExecutionGroup()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "UpperHead", "Overhead");
            EquipmentSet set = new EquipmentSet();
            set.Cells.Add(Rule(torso, "Duster"));
            set.Cells.Add(Rule(legs, "Pants"));
            set.Cells.Add(Rule(head, "Duster"));
            set.Normalize();

            Assert(set.ExecutionOrder.Count == 3, "three execution entries");
            string? dusterKey = set.ExecutionOrder[0].Key;
            Assert(EquipmentSetEditing.MoveExecutionGroup(set, dusterKey, 1), "group move runs");
            Assert(set.ExecutionOrder[0].Cell == torso && set.ExecutionOrder[1].Cell == head
                && set.ExecutionOrder[2].Cell == legs, "Duster group stays together before Pants");
            Assert(EquipmentSetEditing.MoveExecutionGroup(set, set.ExecutionOrder[0].Key, 1),
                "dragging inside the group reorders the cell");
            Assert(set.ExecutionOrder[0].Cell == head && set.ExecutionOrder[1].Cell == torso,
                "internal group order changed");
        }

        private static void TestEquipmentSetEditingMovesExecutionCell()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet();
            EquipmentSetEditing.AddByFootprint(set, Footprint("First", torso));
            EquipmentSetEditing.AddByFootprint(set, Footprint("Second", legs));
            string legsKey = set.ExecutionOrder.First(entry =>
                entry.Kind == EquipmentEntryKind.ApparelCell && entry.Cell == legs).Key;

            Assert(EquipmentSetEditing.MoveExecutionEntry(set, legsKey, 0), "move cell execution entry");
            Assert(set.ExecutionOrder[0].Cell == legs, "moved cell entry is first");
            Assert(!EquipmentSetEditing.MoveExecutionEntry(set, legsKey, 0), "same entry position is a no-op");
        }

        private static void TestEquipmentSetEditingMovesAlternative()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet set = new EquipmentSet();
            ApparelFootprint first = Footprint("First", torso);
            ApparelFootprint second = Footprint("Second", torso);
            EquipmentSetEditing.AddByFootprint(set, first);
            EquipmentSetEditing.AddByFootprint(set, second);

            Assert(EquipmentSetEditing.MoveAlternative(set.Cells[0], "Second", 0), "move changes priority");
            Assert(set.Cells[0].Alternatives[0].DefName == "Second", "moved item is first");
            AssertEqual(0, set.Cells[0].Alternatives[0].Priority);
            Assert(!EquipmentSetEditing.MoveAlternative(set.Cells[0], "Second", 0), "same position is a no-op");
        }

        private static void TestEquipmentSetEditingRemovesFootprint()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            EquipmentSet set = new EquipmentSet();
            ApparelFootprint footprint = Footprint("Robe", torso, legs);
            EquipmentSetEditing.AddByFootprint(set, footprint);

            Assert(EquipmentSetEditing.RemoveByFootprint(set, "Robe", footprint), "remove changes set");
            AssertEqual(0, set.Cells.Count);
            Assert(!EquipmentSetEditing.RemoveByFootprint(set, "Robe", footprint), "second remove is a no-op");
        }

        private static void TestEquipmentSetExecutionOrder()
        {
            ApparelSlotKey torso = TorsoShell();
            EquipmentSet set = new EquipmentSet
            {
                PrimaryEquipmentAlternatives = new List<string> { "Rifle" },
                Cells = new List<CellRule> { Rule(torso, "Duster") },
                Inventory = new List<InventoryTarget> { new InventoryTarget { DefName = "Meal", Expected = 2 } }
            };
            set.Normalize();

            AssertEqual(3, set.ExecutionOrder.Count);
            Assert(set.ExecutionOrder[0].Kind == EquipmentEntryKind.ApparelCell, "cell is first");
            Assert(set.ExecutionOrder[1].Kind == EquipmentEntryKind.Weapon, "weapon follows");
            Assert(set.ExecutionOrder[2].Kind == EquipmentEntryKind.InventoryItem, "inventory follows");
        }

        private static void TestEquipmentViewLayout()
        {
            ApparelSlotKey torso = TorsoShell();
            ApparelSlotKey legs = LegsShell();
            ApparelSlotKey head = new ApparelSlotKey("Human", "UpperHead", "Overhead");
            EquipmentViewLayout layout = EquipmentViewLayout.Build(
                new[] { torso, legs, head, torso },
                cell => cell.ApparelLayerDefName == "Overhead" ? "Head" : "Outer",
                cell => cell.BodyPartGroupDefName);

            AssertEqual(2, layout.Tabs.Count);
            AssertEqual(3, layout.Cells.Count);
            Assert(layout.TryGetCell(torso, out EquipmentViewCell torsoCell) && torsoCell != null, "torso cell exists");
            Assert(torsoCell.TabId == "Outer", "torso tab");
            Assert(torsoCell.RowId == "Torso", "torso row");

            Assert(layout.RenameTab("Outer", "Cuerpo"), "rename tab");
            Assert(layout.RenameRow("Outer", "Torso", "Torso principal"), "rename row");
            Assert(layout.MoveTab("Head", 0), "move tab");
            Assert(layout.MoveRow("Outer", "Legs", 0), "move row");

            Assert(layout.TryGetCell(torso, out EquipmentViewCell after) && after != null, "cell survives rename/reorder");
            Assert(after.Key == torso, "slot identity stable");
            Assert(after.TabId == "Outer" && after.RowId == "Torso", "placement identity stable");
            Assert(layout.Tabs[0].Id == "Head", "tab order applied");
            Assert(layout.Tabs.First(tab => tab.Id == "Outer").Rows[0].Id == "Legs", "row order applied");
        }
        private static void TestEquipmentAssignmentRules()
        {
            List<string> ids = EquipmentAssignmentRules.NormalizeSetIds(
                new[] { "B", " A ", "A", "", null });
            AssertSequence(new[] { "B", "A" }, ids);

            Assert(EquipmentAssignmentRules.IsValidOverride("inventory", "", "", "", "Food"), "inventory override valid");
            Assert(!EquipmentAssignmentRules.IsValidOverride("forced_apparel", "Human", "Torso", "", "Robe"), "forced needs layer");
            Assert(EquipmentAssignmentRules.IsValidOverride("forced_apparel", "Human", "Torso", "Shell", "Robe"), "forced valid");
            Assert(EquipmentAssignmentRules.OverrideKey("inventory", "", "", "", "Food") == "inventory||||Food", "override key");
        }
        private static void TestEquipmentPreWorkRules()
        {
            Assert(EquipmentPreWorkRules.ShouldPrepare("DoBill", "DoBill", false, false, false), "bill is dressable");
            Assert(EquipmentPreWorkRules.ShouldPrepare("Mine", "Mine", false, false, false), "mine is dressable");
            Assert(EquipmentPreWorkRules.ShouldPrepare("ChopTree", "ChopTree", false, false, false), "chop tree is dressable");
            Assert(EquipmentPreWorkRules.ShouldPrepare("PlantsCut", "HarvestDesignated", false, false, false), "plant cutting is dressable");
            Assert(EquipmentPreWorkRules.ShouldPrepare("Haul", "Haul", false, false, false), "haul worktype is allowed");
            Assert(!EquipmentPreWorkRules.ShouldPrepare("Mine", "Mine", true, false, false), "player forced is excluded");
            Assert(EquipmentPreWorkRules.ShouldPrepare("Mine", "Mine", false, true, false), "queued work is dressable");
            Assert(!EquipmentPreWorkRules.ShouldPrepare("Mine", "Wear", false, false, false), "dress job is excluded");
            Assert(!EquipmentPreWorkRules.ShouldPrepare("", "Mine", false, false, false), "missing work giver is excluded");

            // WorkGiverDef.emergency is vanilla's "(E)" marker in the Work tab.
            Assert(!EquipmentPreWorkRules.ShouldPrepare("FightFires", "BeatFire", false, false, true),
                "emergency work giver is excluded");
            Assert(!EquipmentPreWorkRules.ShouldPrepare("DoctorTendEmergency", "TendPatient", false, false, true),
                "urgent tend is excluded");
            Assert(EquipmentPreWorkRules.ShouldPrepare("DoctorTendToHumanlikes", "TendPatient", false, false, false),
                "routine tend is dressable");
            Assert(!EquipmentPreWorkRules.ShouldPrepare("FightFires", "BeatFire", true, false, true),
                "forced emergency giver is still excluded");
        }

        private static void TestEquipmentJobDefStoreFlags()
        {
            string[] wearDefs =
            {
                EquipmentJobDefs.WearFromInventoryDrop,
                EquipmentJobDefs.WearFromInventoryStore,
                EquipmentJobDefs.WearFromGroundDrop,
                EquipmentJobDefs.WearFromGroundStore,
                EquipmentJobDefs.WearFromOutfitStandDrop,
                EquipmentJobDefs.WearFromOutfitStandStore
            };
            foreach (string defName in wearDefs)
            {
                bool expectStore = defName.EndsWith("_Store", StringComparison.Ordinal);
                Assert(EquipmentJobDefs.IsStoreDefName(defName) == expectStore,
                    "store flag follows the _Store suffix for " + defName);
            }
            Assert(!EquipmentJobDefs.IsStoreDefName(null), "null def name is not a store");
            Assert(!EquipmentJobDefs.IsStoreDefName("OrderedWork_RemoveAllWorn_Store"),
                "remove-all-worn is not a replaced-apparel store");
        }

        private static void TestEquipmentEditorContextStartsEmpty()
        {
            EquipmentEditorContext context = new EquipmentEditorContext();
            Assert(context.Kind == EquipmentEditorContextKind.None, "starts with no context");
            Assert(context.GlobalEntryKey == null, "starts without a global entry");
            Assert(context.AddedGlobal, "starts in the global added scope");
            Assert(!context.IsCell && !context.IsWeapon && !context.IsInventory, "no exclusive flag is active");
        }

        private static void TestEquipmentEditorContextCellClearsPickers()
        {
            EquipmentEditorContext context = new EquipmentEditorContext();
            context.SelectWeapon("Rifle");
            Assert(context.IsWeapon, "weapon context active");

            context.SelectCell(true);
            Assert(context.IsCell, "cell takes over the context");
            Assert(context.GlobalEntryKey == null, "cell selection clears the stale global entry");
            Assert(!context.AddedGlobal, "cell selection switches added to local");
            Assert(!context.IsWeapon, "cell selection clears the weapon picker");

            context.SelectInventory("Meal");
            Assert(context.IsInventory, "inventory context active");

            context.SelectCell(true);
            Assert(context.IsCell && !context.IsInventory, "selecting a cell clears the inventory context");

            context.SelectCell(false);
            Assert(context.Kind == EquipmentEditorContextKind.None, "empty cell selection returns to no context");
            Assert(context.GlobalEntryKey == null, "empty cell selection clears the global entry");
            Assert(context.AddedGlobal, "empty cell selection returns added to global");
            Assert(!context.IsInventory, "empty cell selection clears the inventory picker");
        }

        private static void TestEquipmentEditorContextModesExclusive()
        {
            EquipmentEditorContext context = new EquipmentEditorContext();
            context.SelectWeapon("Rifle");
            context.SelectInventory("Meal");
            Assert(context.IsInventory && !context.IsWeapon, "inventory replaces weapon");

            context.SelectWeapon("Knife");
            Assert(context.IsWeapon && !context.IsInventory, "weapon replaces inventory");
            Assert(context.GlobalEntryKey == "Knife", "weapon keeps its entry key");

            context.SelectGlobalEntry(EquipmentEditorContextKind.Cell, null);
            Assert(context.IsCell && !context.IsWeapon && !context.IsInventory, "global cell entry selects the cell context");
            Assert(context.GlobalEntryKey == null, "global cell entry has no global key");

            context.SelectGlobalEntry(EquipmentEditorContextKind.Weapon, "Bow");
            Assert(context.IsWeapon && context.GlobalEntryKey == "Bow", "global weapon entry keeps its key");

            context.SelectGlobalEntry(EquipmentEditorContextKind.Inventory, "Food");
            Assert(context.IsInventory && context.GlobalEntryKey == "Food", "global inventory entry keeps its key");
        }

        private static void TestEquipmentEditorContextTogglesAndReset()
        {
            EquipmentEditorContext context = new EquipmentEditorContext();
            Assert(context.ToggleWeapon("Rifle"), "toggle weapon turns the picker on");
            Assert(context.IsWeapon && context.GlobalEntryKey == "Rifle" && !context.AddedGlobal, "weapon toggle state");
            Assert(!context.ToggleWeapon("Ignored"), "toggle weapon turns the picker off");
            Assert(context.Kind == EquipmentEditorContextKind.None && context.GlobalEntryKey == null && context.AddedGlobal,
                "weapon toggle off clears the context");

            Assert(context.ToggleInventory(), "toggle inventory turns the picker on");
            Assert(context.IsInventory && !context.AddedGlobal && context.GlobalEntryKey == null, "inventory toggle state");
            Assert(!context.ToggleInventory(), "toggle inventory turns the picker off");
            Assert(context.Kind == EquipmentEditorContextKind.None && context.AddedGlobal, "inventory toggle off clears the context");

            context.SelectInventory("Meal");
            context.ResetForTabChange();
            Assert(context.Kind == EquipmentEditorContextKind.None && context.GlobalEntryKey == null,
                "tab change clears the exclusive context");

            context.SelectWeapon("Rifle");
            context.Reset();
            Assert(context.Kind == EquipmentEditorContextKind.None && context.GlobalEntryKey == null && context.AddedGlobal,
                "reset returns to the empty state");
        }

        private static void TestEquipmentWeightCalculatorSumsExpectedGear()
        {
            Dictionary<string, float> masses = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "Duster", 2f },
                { "Parka", 99f },
                { "Rifle", 3.5f },
                { "Knife", 1f },
                { "Food", 0.5f }
            };

            float total = EquipmentWeightCalculator.ExpectedWeight(
                new[] { "Duster" },
                "Rifle",
                new List<InventoryTarget> { new InventoryTarget { DefName = "Food", Expected = 4 } },
                name => masses.TryGetValue(name, out float mass) ? mass : 0f);

            Assert(Math.Abs(total - 7.5f) < 0.001f,
                "effective apparel, first weapon and inventory expected count must sum to 7.5");
        }

        private static void TestEquipmentWeightCalculatorIgnoresUnknown()
        {
            Assert(Math.Abs(EquipmentWeightCalculator.ExpectedWeight(
                Array.Empty<string>(), null, null, _ => 0f)) < 0.001f, "empty gear is zero");
            Assert(Math.Abs(EquipmentWeightCalculator.ExpectedWeight(
                null, null, null, _ => 1f)) < 0.001f, "null gear is zero");
        }

        private static void TestEquipmentTagSharedCoverage()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            EquipmentSet first = new EquipmentSet
            {
                Id = "first",
                Name = "First",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } }
                }
            };
            EquipmentSet second = new EquipmentSet
            {
                Id = "second",
                Name = "Second",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } }
                }
            };
            EquipmentSelection selection = new EquipmentSelection
            {
                DefName = "Coat", SetId = "first", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.Selections.Add(selection);
            plan.ByCell[torso] = selection;

            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(
                new[] { first, second }, plan);
            Assert(states[0].Status == EquipmentTagStatus.Complete, "owner is complete");
            AssertEqual(1, states[0].OwnerCells);
            AssertEqual(0, states[0].SharedCells);
            Assert(states[1].Status == EquipmentTagStatus.Complete, "shared tag is complete");
            AssertEqual(0, states[1].OwnerCells);
            AssertEqual(1, states[1].SharedCells);
        }
        private static void TestEquipmentTagForeignSelection()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            EquipmentSet tag = new EquipmentSet
            {
                Id = "tag",
                Name = "Tag",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } }
                }
            };
            EquipmentSelection foreign = new EquipmentSelection
            {
                DefName = "Armor", SetId = "other", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.Selections.Add(foreign);
            plan.ByCell[torso] = foreign;
            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, plan, new Dictionary<ApparelSlotKey, string>());
            Assert(states[0].Status == EquipmentTagStatus.Inactive,
                "a different Def in the same cell is not pending for this tag");
        }

        private static void TestEquipmentTagEmergencyPaused()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            EquipmentSet tag = new EquipmentSet
            {
                Id = "emergency",
                Name = "Emergency",
                Role = EquipmentSetRole.Emergency,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } }
                }
            };
            EquipmentSelection selection = new EquipmentSelection
            {
                DefName = "Coat", SetId = "emergency", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.Selections.Add(selection);
            plan.ByCell[torso] = selection;
            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, plan, new Dictionary<ApparelSlotKey, string>(), false);
            Assert(states[0].Status == EquipmentTagStatus.Paused, "inactive emergency is paused");
            states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, plan, new Dictionary<ApparelSlotKey, string>(), true);
            Assert(states[0].Status == EquipmentTagStatus.Pending, "drafted emergency is pending");

            EquipmentPlan empty = new EquipmentPlan();
            states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, empty, new Dictionary<ApparelSlotKey, string>(), false);
            Assert(states[0].Status == EquipmentTagStatus.Paused, "inactive emergency is paused");
            states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, empty, new Dictionary<ApparelSlotKey, string>(), true);
            Assert(states[0].Status == EquipmentTagStatus.Inactive, "active emergency without a plan is inactive");

            EquipmentSet emptyTag = new EquipmentSet
            {
                Id = "empty",
                Name = "Empty",
                Role = EquipmentSetRole.Emergency,
                Cells = new List<CellRule>()
            };
            states = EquipmentTagAnalysis.Analyze(
                new[] { emptyTag }, empty, new Dictionary<ApparelSlotKey, string>(), false);
            Assert(states[0].Status == EquipmentTagStatus.Inactive, "emergency without pieces stays inactive");

            EquipmentSelection mandatory = new EquipmentSelection
            {
                DefName = "Armor", SetId = "mandatory",
                Source = EquipmentSelectionSource.Mandatory,
                Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan blocked = new EquipmentPlan();
            blocked.Selections.Add(mandatory);
            blocked.ByCell[torso] = mandatory;
            EquipmentSet mandatorySet = new EquipmentSet
            {
                Id = "mandatory", Name = "Mandatory", Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Armor" } } }
                }
            };
            states = EquipmentTagAnalysis.Analyze(
                new[] { mandatorySet, tag }, blocked,
                new Dictionary<ApparelSlotKey, string>(), false);
            Assert(states[1].Status == EquipmentTagStatus.Inactive,
                "paused must not claim cells blocked by a higher function");
        }
        private static void TestEquipmentTagPending()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            EquipmentSet tag = new EquipmentSet
            {
                Id = "tag",
                Name = "Tag",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } },
                    new CellRule { Cell = head, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Helmet" } } }
                }
            };
            EquipmentPlan plan = new EquipmentPlan();
            EquipmentSelection coat = new EquipmentSelection
            {
                DefName = "Coat", SetId = "tag", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentSelection helmet = new EquipmentSelection
            {
                DefName = "Helmet", SetId = "tag", Cells = new List<ApparelSlotKey> { head }
            };
            plan.Selections.Add(coat);
            plan.Selections.Add(helmet);
            plan.ByCell[torso] = coat;
            plan.ByCell[head] = helmet;

            Dictionary<ApparelSlotKey, string> worn =
                new Dictionary<ApparelSlotKey, string>();
            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, plan, worn);
            Assert(states[0].Status == EquipmentTagStatus.Pending, "planned but unworn is pending");
            AssertEqual(0, states[0].WornCells);
            AssertEqual(2, states[0].PendingCells);

            worn[torso] = "Coat";
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan, worn);
            Assert(states[0].Status == EquipmentTagStatus.Pending, "one worn and one missing is pending");
            AssertEqual(1, states[0].WornCells);
            AssertEqual(1, states[0].PendingCells);

            worn[head] = "Helmet";
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan, worn);
            Assert(states[0].Status == EquipmentTagStatus.Complete, "both worn is complete");

            EquipmentSet alternatives = new EquipmentSet
            {
                Id = "alt",
                Name = "Alternatives",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                    {
                        new CellAlternative { DefName = "Coat" },
                        new CellAlternative { DefName = "Vest", Priority = 1 }
                    } }
                }
            };
            EquipmentSelection plannedCoat = new EquipmentSelection
            {
                DefName = "Coat", SetId = "alt", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan alternativePlan = new EquipmentPlan();
            alternativePlan.Selections.Add(plannedCoat);
            alternativePlan.ByCell[torso] = plannedCoat;
            Dictionary<ApparelSlotKey, string> lowerWorn =
                new Dictionary<ApparelSlotKey, string> { [torso] = "Vest" };
            states = EquipmentTagAnalysis.Analyze(new[] { alternatives },
                alternativePlan, lowerWorn);
            Assert(states[0].Status == EquipmentTagStatus.Pending,
                "a lower worn alternative is pending, not complete");

            EquipmentSelection forcedCoat = new EquipmentSelection
            {
                DefName = "Coat",
                Source = EquipmentSelectionSource.Forced,
                Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan forcedPlan = new EquipmentPlan();
            forcedPlan.Selections.Add(forcedCoat);
            forcedPlan.ByCell[torso] = forcedCoat;
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, forcedPlan,
                new Dictionary<ApparelSlotKey, string>());
            Assert(states[0].Status == EquipmentTagStatus.Contributing,
                "forced alternative contributes without being worn");
            AssertEqual(1, states[0].ForcedCells);
            AssertEqual(0, states[0].PendingCells);
        }
        private static void TestEquipmentPrimaryCoverageActual()
        {
            EquipmentSet tag = new EquipmentSet
            {
                Id = "tag",
                Name = "Tag",
                Role = EquipmentSetRole.Mandatory,
                PrimaryEquipmentAlternatives = new List<string> { "Rifle", "Shotgun" }
            };
            EquipmentPlan plan = new EquipmentPlan
            {
                PrimaryOwnerSetId = "tag",
                PrimaryEquipmentDefName = "Rifle"
            };
            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(
                new[] { tag }, plan, null, true, "Rifle");
            Assert(states[0].PrimaryCoverage == EquipmentTagCoverage.Complete,
                "planned and equipped primary is complete");
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan, null, true, "Shotgun");
            Assert(states[0].PrimaryCoverage == EquipmentTagCoverage.Pending,
                "different listed primary is pending");
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan, null, true, null);
            Assert(states[0].PrimaryCoverage == EquipmentTagCoverage.Pending,
                "planned primary is pending until equipped");
        }
        private static void TestEquipmentInventoryPlanMath()
        {
            InventoryPlanEntry entry = new InventoryPlanEntry
            {
                DefName = "Meal",
                FromSets = 2,
                Delta = 1,
                Target = 3,
                Carried = 1,
                Equipped = 1
            };
            Assert(entry.HasDemand, "sets and override create demand");
            AssertEqual(2, entry.Available);
            AssertEqual(1, entry.Missing);

            InventoryPlanEntry forbidden = new InventoryPlanEntry
            {
                DefName = "Meal",
                Forbidden = true,
                Target = 0
            };
            Assert(forbidden.HasDemand, "forbidden row remains visible");
            AssertEqual(0, forbidden.Missing);
        }

        private static void TestEquipmentInventoryPlanEquipped()
        {
            InventoryPlanEntry entry = new InventoryPlanEntry
            {
                DefName = "Rifle",
                Target = 1,
                Equipped = 1
            };
            Assert(!entry.HasDemand, "equipped alone is a ghost, not demand");
            AssertEqual(1, entry.Available);
            AssertEqual(0, entry.Missing);

            entry.FromSets = 3;
            entry.Target = 3;
            AssertEqual(2, entry.Missing);
        }
        private static void TestEquipmentTagStatus()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            ApparelSlotKey head = new ApparelSlotKey("Human", "Head", "Shell");
            EquipmentSet tag = new EquipmentSet
            {
                Id = "tag",
                Name = "Tag",
                Role = EquipmentSetRole.Mandatory,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } },
                    new CellRule { Cell = head, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Helmet" } } }
                }
            };
            EquipmentPlan plan = new EquipmentPlan();
            EquipmentSelection coat = new EquipmentSelection
            {
                DefName = "Coat", SetId = "tag", Cells = new List<ApparelSlotKey> { torso }
            };
            plan.Selections.Add(coat);
            plan.ByCell[torso] = coat;

            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan);
            AssertEqual(1, states.Count);
            Assert(states[0].Status == EquipmentTagStatus.Contributing, "one of two cells is contributing");
            AssertEqual(2, states[0].DesiredCells);
            AssertEqual(1, states[0].FilledCells);

            EquipmentSelection helmet = new EquipmentSelection
            {
                DefName = "Helmet", SetId = "tag", Cells = new List<ApparelSlotKey> { head }
            };
            plan.Selections.Add(helmet);
            plan.ByCell[head] = helmet;
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan);
            Assert(states[0].Status == EquipmentTagStatus.Complete, "both cells complete the tag");

            plan.Selections.Clear();
            plan.ByCell.Clear();
            states = EquipmentTagAnalysis.Analyze(new[] { tag }, plan);
            Assert(states[0].Status == EquipmentTagStatus.Inactive, "no cells is inactive");
        }

        private static void TestEquipmentTagStatusHigherLayer()
        {
            ApparelSlotKey torso = new ApparelSlotKey("Human", "Torso", "Shell");
            EquipmentSet lower = new EquipmentSet
            {
                Id = "lower",
                Name = "Lower",
                Role = EquipmentSetRole.Principal,
                Cells = new List<CellRule>
                {
                    new CellRule { Cell = torso, Alternatives = new List<CellAlternative>
                        { new CellAlternative { DefName = "Coat" } } }
                }
            };
            EquipmentSelection higher = new EquipmentSelection
            {
                DefName = "Armor", SetId = "higher", Cells = new List<ApparelSlotKey> { torso }
            };
            EquipmentPlan plan = new EquipmentPlan();
            plan.Selections.Add(higher);
            plan.ByCell[torso] = higher;

            List<EquipmentTagState> states = EquipmentTagAnalysis.Analyze(new[] { lower }, plan);
            Assert(states[0].Status == EquipmentTagStatus.Inactive,
                "a higher tag's cell does not complete a lower tag");
        }
        private static void AssertSequence(IEnumerable<string> expected, IEnumerable<string> actual)
        {
            string[] expectedArray = expected.ToArray();
            string[] actualArray = actual.ToArray();
            if (!expectedArray.SequenceEqual(actualArray, StringComparer.Ordinal))
            {
                throw new Exception("Expected [" + string.Join(", ", expectedArray) + "] but got [" + string.Join(", ", actualArray) + "].");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void AssertEqual(int expected, int actual)
        {
            if (expected != actual)
            {
                throw new Exception("Expected " + expected + " but got " + actual + ".");
            }
        }
    }
}
