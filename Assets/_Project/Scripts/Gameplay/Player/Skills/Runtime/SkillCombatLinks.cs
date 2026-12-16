using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class PlayerClassSkillController
    {
        private CombatLinkItems.SkillCast linkedSkill1, linkedSkill2;
        private readonly List<CombatLinkItems.SkillCast> linkedCasts = new List<CombatLinkItems.SkillCast>();

        private void BeginLinkedCast(SkillSlot slot)
        {
            var items = GetComponent<CombatLinkItems>();
            var cast = items != null ? items.BeginSkill(this, slot == SkillSlot.Skill1, GetFacingDirection(), enemyMask) : null;
            if (slot == SkillSlot.Skill1) linkedSkill1 = cast;
            else linkedSkill2 = cast;
            linkedCasts.RemoveAll(entry => entry.Finished);
            if (cast != null) linkedCasts.Add(cast);
        }

        private void ExecuteLinkedImmediate(Action action, SkillSlot slot)
        {
            var cast = slot == SkillSlot.Skill1 ? linkedSkill1 : linkedSkill2;
            bool completed = false;
            try
            {
                cast?.EmitClassAttack(currentClass);
                action();
                completed = true;
            }
            finally { cast?.EndBody(completed); }
        }

        private IEnumerator ExecuteLinkedRoutine(IEnumerator routine, SkillSlot slot)
        {
            var cast = slot == SkillSlot.Skill1 ? linkedSkill1 : linkedSkill2;
            bool completed = false;
            try
            {
                cast?.EmitClassAttack(currentClass);
                while (routine.MoveNext()) yield return routine.Current;
                completed = true;
            }
            finally
            {
                (routine as IDisposable)?.Dispose();
                cast?.EndBody(completed);
            }
        }

        private void CancelLinkedCasts()
        {
            foreach (var cast in linkedCasts) cast.Cancel();
            linkedCasts.Clear();
            linkedSkill1 = linkedSkill2 = null;
        }

        internal float LinkedCooldownRemaining(bool isE)
            => Mathf.Max(0f, (isE ? nextSkill1ReadyTime : nextSkill2ReadyTime) - Time.time);

        internal void ReduceLinkedCooldown(bool isE, float seconds)
        {
            if (seconds <= 0f) return;
            if (isE) nextSkill1ReadyTime = Mathf.Max(Time.time, nextSkill1ReadyTime - seconds);
            else nextSkill2ReadyTime = Mathf.Max(Time.time, nextSkill2ReadyTime - seconds);
        }
    }
}
