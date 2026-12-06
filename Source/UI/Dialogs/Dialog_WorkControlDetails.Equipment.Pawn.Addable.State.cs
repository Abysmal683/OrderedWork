using System.Collections.Generic;
using OrderedWork.Core;
using OrderedWork.Data;
using OrderedWork.Services;
using UnityEngine;
using Verse;

namespace OrderedWork.UI
{
    public partial class Dialog_WorkControlDetails
    {
        private enum AddableMode
        {
            Wear,
            Primary,
            Inventory,
            CellFilter
        }

        private sealed class AddableCandidate
        {
            public string DefName = "";
            public string Label = "";
            public string Details = "";
            public string Tooltip = "";
            public Thing? Thing;
            public readonly List<Thing> Copies = new List<Thing>();
            public int Count;
            public bool IsWeapon;
            public bool IsForbidden;
            public bool Available;
            public Thing? AvailableCopy;
            public int FreeCount;
            public EquipmentCandidateColor Color;
            public List<ApparelSlotKey> Cells = new List<ApparelSlotKey>();
            public Thing? Container;
        }

        private AddableMode addableMode = AddableMode.Wear;
        private string equipmentAddSearch = "";
        private Vector2 equipmentAddScroll;
        private readonly object addScrollOwner = new object();
        private List<AddableCandidate>? equipmentAddCandidates;
        private int equipmentAddCacheTick = -1;
        private string equipmentAddCacheKey = "";
        private Pawn? equipmentAddCachePawn;
        private EquipmentEffectivePlan? equipmentAddCachePlan;
        private List<Thing>? addableScanThings;
        private int addableScanIndex;
        private bool addableScanActive;
        private string addableScanKey = "";
        private Dictionary<string, AddableCandidate>? addableScanGroups;
        private EquipmentEffectivePlan? addableScanPlan;
        private EquipmentCatalogSnapshot? addableScanCatalog;

        private void ToggleAddableMode(AddableMode mode)
        {
            SetAddableMode(addableMode == mode ? AddableMode.Wear : mode);
        }

        private void SetAddableMode(AddableMode mode)
        {
            addableMode = mode;
            if (mode != AddableMode.CellFilter)
            {
                selectedPawnCells.Clear();
            }
            equipmentAddCandidates = null;
            equipmentAddCacheTick = -1;
        }
    }
}
