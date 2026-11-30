using System;
using System.Collections.Generic;

[Serializable]
public class DuelCard
{
    public string id, displayName, rarity, synergy, effectId;
    public int atk, defense;
    public bool HasBeenPlayed;
    public int playedTurn = -1;
    public DuelCard Clone() { return (DuelCard)MemberwiseClone(); }
}

public enum DuelPhase { Draw, Main, Battle, End, Victory, Defeat, Surrendered }
public enum DuelSide { Player, Enemy }

public sealed class Duelist
{
    public DuelSide side;
    public int lp;
    public readonly List<DuelCard> deck = new List<DuelCard>();
    public readonly List<DuelCard> hand = new List<DuelCard>();
    public readonly List<DuelCard> field = new List<DuelCard>();
    public readonly List<DuelCard> graveyard = new List<DuelCard>();
    public readonly bool[] attackUsed = new bool[3];
    public Duelist(DuelSide side, int lp) { this.side = side; this.lp = lp; }
}

[Serializable]
public sealed class DuelRulesConfig
{
    public int startingHand = 5, handLimit = 7, fieldSlots = 3, synergyBonus = 100, maxSynergyBonus = 300;
    public bool skipPlayerDrawOnTurnOne = true, cannotAttackOnPlayTurn = true, destroyTargetOnPositive = true, destroyAttackerOnBounce = false, targetOnlyDefense = true;
}

public sealed class DuelActionResult
{
    public readonly List<string> log = new List<string>();
    public bool targetDestroyed, attackerDestroyed, directAttack, ended;
}

public sealed class DuelState
{
    public DuelPhase phase;
    public int turn, playerLp, enemyLp;
    public readonly List<string> log = new List<string>();
}

public sealed class CardDuel
{
    public readonly Duelist player, enemy;
    public readonly DuelRulesConfig rules;
    public DuelPhase phase = DuelPhase.Draw;
    public int turn = 1;
    public DuelSide activeSide = DuelSide.Player;
    readonly Random random;
    public CardDuel(List<DuelCard> playerDeck, List<DuelCard> enemyDeck, int playerLp, int enemyLp, DuelRulesConfig rules, int seed = 1)
    {
        this.rules = rules ?? new DuelRulesConfig(); random = new Random(seed);
        player = new Duelist(DuelSide.Player, playerLp); enemy = new Duelist(DuelSide.Enemy, enemyLp);
        player.deck.AddRange(CloneDeck(playerDeck)); enemy.deck.AddRange(CloneDeck(enemyDeck)); Shuffle(player.deck); Shuffle(enemy.deck);
        for (int i=0; i<rules.startingHand; i++) { Draw(player, new List<string>()); Draw(enemy, new List<string>()); }
    }
    static List<DuelCard> CloneDeck(List<DuelCard> source) { var result=new List<DuelCard>(); foreach(var c in source) result.Add(c.Clone()); return result; }
    void Shuffle(List<DuelCard> cards) { for(int i=cards.Count-1;i>0;i--){int j=random.Next(i+1);var c=cards[i];cards[i]=cards[j];cards[j]=c;} }
    Duelist Get(DuelSide side) { return side==DuelSide.Player?player:enemy; }
    public int Draw(Duelist who, List<string> log)
    {
        if(who.deck.Count==0 && who.graveyard.Count>0){who.deck.AddRange(who.graveyard);who.graveyard.Clear();Shuffle(who.deck);log.Add((who.side==DuelSide.Player?"Player":"Enemy")+" deck empty: graveyard shuffled back into the deck.");}
        if(who.deck.Count==0){log.Add((who.side==DuelSide.Player?"Player":"Enemy")+" has no cards to draw.");return 0;}
        if(who.hand.Count>=rules.handLimit){log.Add((who.side==DuelSide.Player?"Player":"Enemy")+" hand is full; draw skipped.");return 0;}
        who.hand.Add(who.deck[0]);who.deck.RemoveAt(0);return 1;
    }
    public DuelActionResult Play(DuelSide side, int handIndex)
    {
        var r=new DuelActionResult(); var who=Get(side);
        if(side!=activeSide||phase!=DuelPhase.Main){r.log.Add("You can only play cards during your Main phase.");return r;}
        if(handIndex<0||handIndex>=who.hand.Count){r.log.Add("No card selected in hand.");return r;}
        if(who.field.Count>=rules.fieldSlots){r.log.Add("Field is full ("+rules.fieldSlots+"/"+rules.fieldSlots+").");return r;}
        var card=who.hand[handIndex];who.hand.RemoveAt(handIndex);card.HasBeenPlayed=true;card.playedTurn=turn;who.field.Add(card);
        r.log.Add((side==DuelSide.Player?"You":"Enemy")+" played "+card.displayName+" (ATK "+card.atk+" / DEF "+card.defense+").");return r;
    }
    public bool CanCardAttack(DuelSide side, int fieldIndex)
    {
        var who = Get(side);
        if (fieldIndex < 0 || fieldIndex >= who.field.Count || fieldIndex >= who.attackUsed.Length) return false;
        if (who.attackUsed[fieldIndex]) return false;
        if (rules.cannotAttackOnPlayTurn && who.field[fieldIndex].playedTurn == turn) return false;
        return true;
    }
    public bool HasReadyAttacker(DuelSide side)
    {
        var who = Get(side);
        for (int i = 0; i < who.field.Count; i++) if (CanCardAttack(side, i)) return true;
        return false;
    }
    public DuelActionResult Attack(DuelSide side,int attackerIndex,int targetIndex)
    {
        var r=new DuelActionResult();var attackerSide=Get(side);var defenderSide=Get(side==DuelSide.Player?DuelSide.Enemy:DuelSide.Player);
        if(side!=activeSide||phase!=DuelPhase.Battle||attackerIndex<0||attackerIndex>=attackerSide.field.Count)return r;
        var a=attackerSide.field[attackerIndex];
        if(!CanCardAttack(side,attackerIndex))return r;
        attackerSide.attackUsed[attackerIndex]=true;
        if(defenderSide.field.Count==0)
        {
            int dmg=a.atk+SynergyBonus(attackerSide,a);
            defenderSide.lp-=dmg;r.directAttack=true;
            r.log.Add(a.displayName+" attacks directly for "+dmg+" damage.");
        }
        else if(targetIndex>=0&&targetIndex<defenderSide.field.Count)
        {
            var t=defenderSide.field[targetIndex];
            int effAtk=a.atk+SynergyBonus(attackerSide,a);
            int diff=effAtk-t.defense;
            if(diff>0)
            {
                defenderSide.lp-=diff;
                if(rules.destroyTargetOnPositive)
                {
                    r.targetDestroyed=true;
                    r.log.Add(a.displayName+" ("+effAtk+") hits "+t.displayName+" (DEF "+t.defense+"): "+diff+" damage, "+t.displayName+" destroyed.");
                    defenderSide.field.RemoveAt(targetIndex);
                    defenderSide.graveyard.Add(t);
                }
                else
                {
                    r.log.Add(a.displayName+" ("+effAtk+") hits "+t.displayName+" (DEF "+t.defense+"): "+diff+" damage.");
                }
            }
            else if(diff<0)
            {
                int bounce=-diff;attackerSide.lp-=bounce;
                r.log.Add(a.displayName+" ("+effAtk+") hits "+t.displayName+" (DEF "+t.defense+"): bounced, "+(side==DuelSide.Player?"you":"enemy")+" take "+bounce+".");
                if(rules.destroyAttackerOnBounce)
                {
                    r.attackerDestroyed=true;
                    attackerSide.field.RemoveAt(attackerIndex);
                    attackerSide.graveyard.Add(a);
                    for(int k=attackerIndex;k<attackerSide.attackUsed.Length-1;k++) attackerSide.attackUsed[k]=attackerSide.attackUsed[k+1];
                    attackerSide.attackUsed[attackerSide.attackUsed.Length-1]=false;
                }
            }
            else r.log.Add(a.displayName+" hits "+t.displayName+": equal DEF, no damage.");
        }
        CheckWin(r);return r;
    }
    void CheckWin(DuelActionResult r){if(enemy.lp<=0){phase=DuelPhase.Victory;r.ended=true;r.log.Add("Victory!");}else if(player.lp<=0){phase=DuelPhase.Defeat;r.ended=true;r.log.Add("Defeat.");}else if(CheckOutOfCards(r.log))r.ended=true;}
    // A side is out only when it has nothing left anywhere (hand, deck, graveyard, AND field).
    static bool OutOfCards(Duelist d){return d.hand.Count==0&&d.deck.Count==0&&d.graveyard.Count==0&&d.field.Count==0;}
    // The side that ran out loses at once. If the player is out (or both are), the player is defeated; otherwise the player wins.
    public bool CheckOutOfCards(List<string> log){if(phase==DuelPhase.Victory||phase==DuelPhase.Defeat||phase==DuelPhase.Surrendered)return false;bool p=OutOfCards(player),e=OutOfCards(enemy);if(!p&&!e)return false;if(p){phase=DuelPhase.Defeat;log.Add("You have no cards left to play. Defeat.");}else{phase=DuelPhase.Victory;log.Add("Enemy has no cards left to play. Victory!");}return true;}
    public int SynergyBonus(Duelist who,DuelCard card){int matching=0;foreach(var c in who.field)if(c!=card&&c.synergy==card.synergy)matching++;return Math.Min(rules.maxSynergyBonus,matching*rules.synergyBonus);}
    public DuelActionResult BeginTurn(){var r=new DuelActionResult();if(phase==DuelPhase.Victory||phase==DuelPhase.Defeat||phase==DuelPhase.Surrendered)return r;phase=DuelPhase.Draw;if(!(turn==1&&activeSide==DuelSide.Player&&rules.skipPlayerDrawOnTurnOne))Draw(Get(activeSide),r.log);phase=DuelPhase.Main;Array.Clear(Get(activeSide).attackUsed,0,Get(activeSide).attackUsed.Length);CheckOutOfCards(r.log);return r;}
    public void BeginBattlePhase(){if(phase==DuelPhase.Main)phase=DuelPhase.Battle;}
    public void EndTurn(List<string> log){if(phase==DuelPhase.Victory||phase==DuelPhase.Defeat||phase==DuelPhase.Surrendered)return;var who=Get(activeSide);while(who.hand.Count>rules.handLimit){var c=who.hand[who.hand.Count-1];who.hand.RemoveAt(who.hand.Count-1);who.graveyard.Add(c);log.Add((activeSide==DuelSide.Player?"Player":"Enemy")+" discarded "+c.displayName+" to the graveyard.");}activeSide=activeSide==DuelSide.Player?DuelSide.Enemy:DuelSide.Player;turn++;phase=DuelPhase.Draw;}
    public DuelState Snapshot(){return new DuelState{phase=phase,turn=turn,playerLp=player.lp,enemyLp=enemy.lp};}
}
