using System.Collections.Generic;
using System.Linq;
using KSerialization;
using TUNING;
using UnityEngine;

namespace StorageNetwork
{
    /// <summary>
    /// Charges the power banks inside the Flydos that come near, and gets those with an empty one going again. It fills a
    /// battery of its own slowly, since a Flydo passing by needs more at once than a wire can carry.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class WirelessCharger : KMonoBehaviour, ISim1000ms
    {
        public const int Range = 12;
        /// <summary>From the wire, and what is left of it: a fifth is lost.</summary>
        public const float Watts = 600f, StoredWatts = 480f;
        /// <summary>To all Flydos together, in joules per second.</summary>
        private const float Output = 2000f;
        private const float Capacity = ElectrobankConfig.POWER_CAPACITY;
        /// <summary>What a power bank lying on the floor gets before it goes into a Flydo. Below a fifth of a full one, the Flydo would ask duplicants for another.</summary>
        private const float Jump = Capacity / 4f;

        private static StatusItem status;

        /// <summary>Joules in its own battery.</summary>
        [Serialize] private float stored;

        private Operational operational;
        private int cell, near, stranded;
        private float given;
        /// <summary>A Flydo on the floor and an empty power bank are there, and only the charge is lacking.</summary>
        private bool saving;
        private string shown;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            operational = GetComponent<Operational>();
            cell = Grid.PosToCell(this);
            if (status == null)
                status = new StatusItem("StorageNetworkCharger", "", "", "", StatusItem.IconType.Info, NotificationType.Neutral,
                    false, OverlayModes.None.ID, 129022, false, (text, data) => ((WirelessCharger)data).Describe());
            GetComponent<KSelectable>().AddStatusItem(status, this);
            Show();
        }

        private bool SwitchedOn => operational.GetFlag(LogicOperationalController.LogicOperationalFlag) && GetComponent<BuildingEnabledButton>().IsEnabled;

        public void Sim1000ms(float dt)
        {
            // Only what the wire has delivered since the last time.
            if (operational.IsActive && operational.IsOperational) stored = Mathf.Min(Capacity, stored + StoredWatts * dt);
            near = stranded = 0;
            given = 0f;
            saving = false;
            if (SwitchedOn) Serve(dt);
            operational.SetActive(operational.IsOperational && stored < Capacity);
            Show();
        }

        private void Serve(float dt)
        {
            var banks = new List<Electrobank>();
            foreach (RobotAi.Instance robot in Components.LiveRobotsIdentities.Items.ToList())
            {
                GameObject go = robot.gameObject;
                if (go == null || !go.HasTag(GameTags.Robots.Models.FetchDrone) || go.HasTag(GameTags.Dead) || !InReach(Grid.PosToCell(go))) continue;
                // On its way in the hands of a duplicant.
                if (go.TryGetComponent(out Pickupable pickup) && pickup.storage != null) continue;
                near++;
                Storage socket = go.GetComponents<Storage>().FirstOrDefault(storage => storage.storageID == GameTags.ChargedPortableBattery);
                if (socket == null) continue;
                GameObject inside = socket.items.Find(item => item != null);
                if (inside == null) Revive(socket);
                // A disposable one would last for ever.
                else if (inside.TryGetComponent(out Electrobank bank) && bank.rechargeable) banks.Add(bank);
            }
            float[] shares = Network.ShareCharge(banks.ConvertAll(bank => bank.Charge), Capacity, Network.Spendable(stored, Output * dt, saving));
            float sum = 0f;
            for (int i = 0; i < shares.Length; i++) if (shares[i] > 0f) sum += banks[i].AddPower(shares[i]);
            stored -= sum;
            given = sum / dt;
        }

        private bool InReach(int other)
        {
            if (!Grid.IsValidCell(other) || Grid.WorldIdx[other] != Grid.WorldIdx[cell]) return false;
            CellOffset away = Grid.GetOffset(cell, other);
            return Mathf.Abs(away.x) <= Range && Mathf.Abs(away.y) <= Range;
        }

        /// <summary>Flydos drop their power bank where they run out, so it usually lies next to them.</summary>
        private void Revive(Storage socket)
        {
            stranded++;
            Pickupable empty = EmptyBank(Grid.PosToCell(socket));
            if (empty == null) return;
            if (stored < Jump)
            {
                saving = true;
                return;
            }
            var bank = Electrobank.ReplaceEmptyWithCharged(empty.gameObject, dropFromStorage: true).GetComponent<Electrobank>();
            bank.RemovePower(Capacity - Jump, dropWhenEmpty: false);
            stored -= Jump;
            socket.Store(bank.gameObject, hide_popups: true);
            stranded--;
        }

        private Pickupable EmptyBank(int from)
        {
            Grid.CellToXY(cell, out int x, out int y);
            ListPool<ScenePartitionerEntry, WirelessCharger>.PooledList found = ListPool<ScenePartitionerEntry, WirelessCharger>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x - Range, y - Range, 2 * Range + 1, 2 * Range + 1, GameScenePartitioner.Instance.pickupablesLayer, found);
            Pickupable nearest = null;
            int least = int.MaxValue;
            foreach (ScenePartitionerEntry entry in found)
            {
                var item = entry.obj as Pickupable;
                // Not one that somebody is on the way to.
                if (item == null || item.storage != null || item.ReservedAmount > 0f || !item.KPrefabID.HasTag(GameTags.EmptyPortableBattery)) continue;
                int there = Grid.PosToCell(item);
                if (!InReach(there)) continue;
                int distance = Grid.GetCellDistance(from, there);
                if (distance >= least) continue;
                least = distance;
                nearest = item;
            }
            found.Recycle();
            return nearest;
        }

        private void Show()
        {
            string anim = !SwitchedOn || (!operational.IsOperational && stored <= 0f) ? "off" : given > 0f ? "working_loop" : "on";
            if (shown == anim) return;
            shown = anim;
            GetComponent<KBatchedAnimController>().Play(anim, KAnim.PlayMode.Loop);
        }

        private string Describe()
        {
            string text = string.Format(ModStrings.ChargerHolds, GameUtil.GetFormattedJoules(stored), GameUtil.GetFormattedJoules(Capacity));
            if (!SwitchedOn) return text + "\n" + ModStrings.SwitchedOff;
            if (!operational.IsOperational) text += "\n" + ModStrings.ChargerNoPower;
            text += "\n" + (given > 0f ? string.Format(ModStrings.Charges, near, GameUtil.GetFormattedWattage(given)) : near > 0 ? string.Format(ModStrings.FlydosNear, near) : ModStrings.NoFlydos);
            if (stranded > 0) text += "\n" + string.Format(saving ? ModStrings.ReviveWaits : ModStrings.NoEmptyBank, stranded);
            return text;
        }
    }

    public class WirelessChargerConfig : IBuildingConfig
    {
        public const string ID = "StorageNetworkWirelessCharger";

        /// <summary>Flydos come with the Bionic Booster Pack.</summary>
        public static bool Available => DlcManager.IsContentSubscribed("DLC3_ID");
        public override string[] GetRequiredDlcIds() => DlcManager.DLC3;

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "storagenetwork_charger_kanim", 30, 60f,
                new[] { 200f, 50f }, new[] { "Steel", "Plastic" }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = WirelessCharger.Watts;
            def.SelfHeatKilowattsWhenActive = 1f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
            def.Floodable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go) => ShowRange(go);
        public override void DoPostConfigureUnderConstruction(GameObject go) => ShowRange(go);

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LogicOperationalController>();
            go.AddOrGet<EnergyConsumer>();
            go.AddOrGet<WirelessCharger>();
            ShowRange(go);
        }

        private static void ShowRange(GameObject go)
        {
            var range = go.AddOrGet<RangeVisualizer>();
            range.RangeMin = new Vector2I(-WirelessCharger.Range, -WirelessCharger.Range);
            range.RangeMax = new Vector2I(WirelessCharger.Range, WirelessCharger.Range);
            // It goes through walls.
            range.TestLineOfSight = false;
        }
    }
}
