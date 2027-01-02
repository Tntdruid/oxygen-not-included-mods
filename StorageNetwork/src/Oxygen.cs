using UnityEngine;

namespace StorageNetwork
{
    /// <summary>A building that makes oxygen, so the game does not warn that the colony has none.</summary>
    public class OxygenSource : KMonoBehaviour
    {
        protected override void OnSpawn()
        {
            base.OnSpawn();
            Tutorial.Instance.oxygenGenerators.Add(gameObject);
        }

        protected override void OnCleanUp()
        {
            Tutorial.Instance.oxygenGenerators.Remove(gameObject);
            base.OnCleanUp();
        }

        /// <summary>For the daily report, where the game also looks before it warns that too little is made.</summary>
        public static void Report(Component maker, float mass) =>
            ReportManager.Instance.ReportValue(ReportManager.ReportType.OxygenCreated, mass, maker.gameObject.GetProperName());
    }
}
