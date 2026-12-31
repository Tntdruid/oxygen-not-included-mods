using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Sends an automation signal by how much the network holds of the chosen items together. Two limits, as on the game's
    /// Smart Battery, so that it does not switch back and forth.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class NetworkSensor : StoragePort, IActivationRangeTarget, ISim1000ms
    {
        public static readonly HashedString PortId = new HashedString("StorageNetworkSensor");

        [Serialize] private float low = 1000f;
        [Serialize] private float high = 5000f;
        /// <summary>Green when there is much, instead of when there is little.</summary>
        [Serialize] private bool reversed;
        /// <summary>There has been little, and not yet much again.</summary>
        [Serialize] private bool filling;

        private LogicPorts ports;
        private float mass;
        private string shown;

        protected override string Idle => "";
        protected override bool NeedsBuilding => false;
        private bool Ready => Online && Accepted.Count > 0;
        /// <summary>Red when it cannot count, so that nothing runs without anyone keeping an eye on it.</summary>
        private bool Green => Ready && filling != reversed;

        protected override void OnSpawn()
        {
            ports = GetComponent<LogicPorts>();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Subscribe((int)GameHashes.RefreshUserMenu, OnMenu);
            base.OnSpawn();
            Measure();
        }

        private void OnCopySettings(object data)
        {
            var source = (data as GameObject)?.GetComponent<NetworkSensor>();
            if (source == null) return;
            low = source.low;
            high = source.high;
            reversed = source.reversed;
            Measure();
        }

        private void OnMenu(object data) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(
            "action_switch_toggle", reversed ? ModStrings.GreenWhenLow : ModStrings.GreenWhenHigh, () =>
            {
                reversed = !reversed;
                Measure();
            }, Action.NumActions, null, null, null, reversed ? ModStrings.GreenWhenLowTooltip : ModStrings.GreenWhenHighTooltip));

        public void Sim1000ms(float dt) => Measure();

        private void Measure()
        {
            if (ports == null) return;
            if (Ready)
            {
                Group group = Group;
                mass = Accepted.Sum(tag => Machine.InStock(group, tag));
                filling = Network.Filling(filling, mass, low, high);
            }
            ports.SendSignal(PortId, Green ? 1 : 0);
        }

        protected override void Refresh()
        {
            string anim = !Ready ? "off" : Green ? "green" : "red";
            if (shown == anim) return;
            shown = anim;
            Look.Play(this, anim);
        }

        protected override string Describe()
        {
            if (Group == null || State == PortState.NoCable) return ModStrings.NoCable;
            if (!Online) return ModStrings.Offline;
            if (Accepted.Count == 0) return ModStrings.NothingCounted;
            return string.Format(ModStrings.Counted, GameUtil.GetFormattedMass(mass)) + "\n"
                + string.Format(Green ? ModStrings.GreenUntil : ModStrings.RedUntil,
                    filling ? string.Format(ModStrings.AtLeast, GameUtil.GetFormattedMass(high)) : string.Format(ModStrings.AtMost, GameUtil.GetFormattedMass(low)));
        }

        // The game's screen keeps its first value at or above its second.
        public float ActivateValue { get => high; set { high = Mathf.Max(0f, value); Measure(); } }
        public float DeactivateValue { get => low; set { low = Mathf.Max(0f, value); Measure(); } }
        public float MinValue => 0f;
        public float MaxValue => 100000f;
        public bool UseWholeNumbers => true;
        public string ActivationRangeTitleText => ModStrings.SensorTitle;
        public string ActivateSliderLabelText => ModStrings.SensorHigh;
        public string DeactivateSliderLabelText => ModStrings.SensorLow;
        public string ActivateTooltip => reversed ? ModStrings.SensorHighGreen : ModStrings.SensorHighRed;
        public string DeactivateTooltip => reversed ? ModStrings.SensorLowRed : ModStrings.SensorLowGreen;
    }

    public class SensorConfig : PortConfig
    {
        public const string ID = "StorageNetworkSensor";

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = CreateDef(ID, "storagenetwork_sensor_kanim");
            def.ObjectLayer = ObjectLayer.Building;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.AlwaysOperational = true;
            def.LogicOutputPorts = new List<LogicPorts.Port>
            {
                LogicPorts.Port.OutputPort(NetworkSensor.PortId, new CellOffset(0, 0), ModStrings.SensorPort, ModStrings.SensorPortGreen, ModStrings.SensorPortRed, show_wire_missing_icon: true)
            };
            GeneratedBuildings.RegisterWithOverlay(OverlayModes.Logic.HighlightItemIDs, ID);
            return def;
        }

        protected override bool HasSignal => true;

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.GetComponent<Storage>().storageFilters = Items.WithFluids;
            go.GetComponent<CopyBuildingSettings>().copyGroupTag = new Tag(ID);
        }

        protected override void AddPort(GameObject go) => go.AddOrGet<NetworkSensor>();
    }
}
