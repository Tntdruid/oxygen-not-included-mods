using KSerialization;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A slider for a machine that runs by itself: how much of its liquid stays in the network for other uses.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class KeepInNetwork : KMonoBehaviour, ISingleSliderControl
    {
        [SerializeField] public Tag liquid;
        [Serialize] private float mass;

        public float Of(Tag ingredient) => ingredient == liquid ? mass : 0f;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<KeepInNetwork>();
            if (source != null) mass = source.mass;
        }

        public string SliderTitleKey => ModStrings.PressTitleKey;
        public string SliderUnits => STRINGS.UI.UNITSUFFIXES.MASS.KILOGRAM;
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 0f;
        public float GetSliderMax(int index) => 50000f;
        public float GetSliderValue(int index) => mass;
        public void SetSliderValue(float value, int index) => mass = Mathf.Max(0f, value);
        public string GetSliderTooltipKey(int index) => ModStrings.KeepLiquidTooltipKey;
        public string GetSliderTooltip(int index) => string.Format(Strings.Get(ModStrings.KeepLiquidTooltipKey), liquid.ProperName());
    }
}
