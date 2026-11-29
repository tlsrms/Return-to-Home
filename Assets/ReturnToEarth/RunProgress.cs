using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReturnToEarth
{
    internal static class RunProgress
    {
        public const string SurveyScene = "Assets/Scenes/ReturnToEarth.unity";
        public const string OutpostScene = "Assets/Scenes/ReturnToEarthOutpost.unity";

        public static bool TryLoadScene(string path)
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath(path);
            if (buildIndex >= 0)
                return SceneManager.LoadSceneAsync(buildIndex) != null;

#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path) != null)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    path, new LoadSceneParameters(LoadSceneMode.Single)) != null;
#endif

            Debug.LogError($"Cannot load '{path}'. Enable it in the active Build Profile scene list.");
            return false;
        }

        public static SalvageEconomy Economy { get; private set; } = new SalvageEconomy();
        public static int Trips { get; private set; }
        public static int? LastReturnCount { get; private set; }
        public static int LastAutoCount { get; private set; }
        public static float SinceTick { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Economy = new SalvageEconomy();
            Trips = 0;
            LastReturnCount = null;
            LastAutoCount = 0;
            SinceTick = 0;
        }

        public static int StartTrip() => ++Trips;

        public static void Unload(SurveyLoad load)
        {
            LastReturnCount = load.Count;
            LastAutoCount = Economy.EndSurvey();
            int stockBefore = Economy.ScrapCount();
            load.UnloadInto(Economy.Stock);
            Debug.Assert(Economy.ScrapCount() == stockBefore + LastReturnCount && load.Count == 0);
        }

        public static void Advance(float dt)
        {
            SinceTick += dt;
            while (SinceTick >= SalvageEconomy.Step)
            {
                SinceTick -= SalvageEconomy.Step;
                Economy.Tick();
            }
        }
    }
}
