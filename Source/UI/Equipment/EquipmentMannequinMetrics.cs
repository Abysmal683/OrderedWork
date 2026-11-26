using UnityEngine;

namespace OrderedWork.UI
{
    /// <summary>
    /// Tuning values for the static mannequin preview. Kept out of the renderer so
    /// position, scale and list spacing can be adjusted without hunting literals.
    /// </summary>
    internal static class EquipmentMannequinMetrics
    {
        public const float BodyScale = 0.82f;
        public const float BodyFallbackDrawSize = 1.5f;
        public const float HeadDown = 0.025f;
        // The vanilla BeltOffsetAt already positions packs; keep 0 unless a deliberate bias is needed.
        public const float BackUtilityDown = 0f;

        public const float TitleHeight = 20f;
        public const float ContentTop = 22f;
        public const float SectionGap = 8f;
        public const float BodyColumnWeight = 0.55f;
        public const float ListColumnWeight = 0.45f;

        public const float ListHeaderHeight = 20f;
        public const float ListTop = 22f;
        public const float EmptyTop = 24f;
        public const float RowHeight = 36f;
        public const float RowGap = 4f;
        public const float ListFooterHeight = 20f;
        public const float ListMinWidth = 120f;
        public const float FooterLabelHeight = 18f;

        public const float RowIconX = 3f;
        public const float RowIconY = 5f;
        public const float RowIconSize = 24f;
        public const float RowLabelX = 32f;
        public const float RowLabelHeight = 18f;
        public const float RowLayerY = 17f;
        public const float RowLayerHeight = 16f;
        public const float RowTextInset = 36f;

        public const float HeadAnchorY = 0.08f;
        public const float NeckAnchorY = 0.16f;
        public const float ShoulderAnchorY = 0.22f;
        public const float ArmAnchorY = 0.3f;
        public const float TorsoAnchorY = 0.34f;
        public const float LegsAnchorY = 0.62f;
        public const float FeetAnchorY = 0.86f;
        public const float DefaultAnchorY = 0.4f;

        public static readonly Color BodyTint = new Color(0.55f, 0.55f, 0.58f, 1f);
        public static readonly Color HeadTint = new Color(0.58f, 0.58f, 0.61f, 1f);
    }
}
