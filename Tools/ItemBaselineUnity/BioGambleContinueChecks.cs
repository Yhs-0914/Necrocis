using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;
namespace NecrocisEditor
{
    public static class BioGambleContinueChecks
    {
        [Serializable] private class FieldInfo { public string saveRoot; public string[] coldOffers; }
        private static FieldInfo prior;
        public static void Run()
        {
            string field=Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"gamble-069","field","checks.json");
            prior=JsonUtility.FromJson<FieldInfo>(File.ReadAllText(field));
            HubItemPlayMode.Run("gambleContinue",new HubItemReport(),CheckContinue,continueFrom:prior.saveRoot,initialScene:SceneLoader.SCENE_INTESTINE);
        }
        private static IEnumerator CheckContinue(PlayerController owner)
        {
            var ui=UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();
            var panel=Get<GameObject>(ui,"stackChoicePanel");
            double until=Time.realtimeSinceStartupAsDouble+8;
            while(SceneLoader.Instance.IsLoading && Time.realtimeSinceStartupAsDouble<until)yield return null;
            until=Time.realtimeSinceStartupAsDouble+3;
            while(!(Get<ModalInputScope>(ui,"inputScope")?.CanInteract??false) && Time.realtimeSinceStartupAsDouble<until)yield return null;
            Check(!SceneLoader.Instance.IsLoading && (Get<ModalInputScope>(ui,"inputScope")?.CanInteract??false),"loading screen released and restored panel owns input");
            var progress=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(progress);
            var shown=Get<IList>(ui,"currentChoices").Cast<object>().Select(x=>x.ToString()).ToArray();
            Check(owner.GetComponent<PlayerItemManager>().ContainsItem("bio_gamble"),"069 restored from first process");
            Check(progress.hasOpenLevelUpChoice && progress.pendingLevelUpChoices==1 && panel.activeInHierarchy,"active and queued choice on saved terrain");
            Check(prior.coldOffers.SequenceEqual(shown),"same five stats in the same order after main-menu Continue and biome travel");
            var buttons=Get<Button[]>(ui,"statButtons");
            buttons[0].onClick.Invoke();
            var done=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(done);
            Check(done.selectionHistory.Count==1 && !done.hasOpenLevelUpChoice,"restored panel accepts a real selection");
            until=Time.realtimeSinceStartupAsDouble+5;
            while(LevelUpManager.HasPendingLevelUp() && Time.realtimeSinceStartupAsDouble<until)yield return null;
            yield return null;
            LevelUpManager.CaptureProgress(done);
            Check(done.pendingLevelUpChoices==0 && done.hasOpenLevelUpChoice && panel.activeInHierarchy,"next earned choice presented exactly once");
        }
    }
}
