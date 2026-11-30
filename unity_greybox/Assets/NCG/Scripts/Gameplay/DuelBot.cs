using System;
using System.Collections.Generic;

public sealed class DuelBot
{
    readonly CardDuel duel;
    readonly Random random;
    public DuelBot(CardDuel duel, int seed=7){this.duel=duel;random=new Random(seed);}
    public List<string> TakeTurn()
    {
        var log=new List<string>();if(duel.activeSide!=DuelSide.Enemy)return log;log.AddRange(duel.BeginTurn().log);
        while(duel.phase==DuelPhase.Main&&duel.enemy.field.Count<duel.rules.fieldSlots&&duel.enemy.hand.Count>0){int index=ChooseCard();log.AddRange(duel.Play(DuelSide.Enemy,index).log);}
        duel.BeginBattlePhase();for(int i=0;i<duel.enemy.field.Count&&duel.phase==DuelPhase.Battle;i++){int target=ChooseTarget(i);if(target>=0||duel.player.field.Count==0)log.AddRange(duel.Attack(DuelSide.Enemy,i,target).log);}
        duel.EndTurn(log);return log;
    }
    int ChooseCard(){int best=0;int bestScore=int.MinValue;for(int i=0;i<duel.enemy.hand.Count;i++){var c=duel.enemy.hand[i];int score=c.atk;if(duel.player.field.Count>0&&c.atk>duel.player.field[0].defense)score+=c.defense/2;if(score>bestScore){best=i;bestScore=score;}}return best;}
    int ChooseTarget(int attackerIndex){if(duel.player.field.Count==0)return -1;var attacker=duel.enemy.field[attackerIndex];int chosen=-1;int best=int.MinValue;for(int i=0;i<duel.player.field.Count;i++){int diff=attacker.atk+duel.SynergyBonus(duel.enemy,attacker)-duel.player.field[i].defense;if(diff<0)continue;int score=diff+(diff>0?500:0);if(score>best){best=score;chosen=i;}}return chosen;}
}
