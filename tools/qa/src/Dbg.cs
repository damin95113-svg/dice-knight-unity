using System; using System.Linq; using DiceKnight; using R = DiceKnight.Rules;
namespace DkQa { public static class Dbg { public static void Dump(State S, Bot bot) {
  if (Environment.GetEnvironmentVariable("DKQA_DEBUG") != S.turn.ToString()) return;
  Console.WriteLine($"stage {S.stage} turn {S.turn} hp {S.hp} dice {string.Join(",", S.dice.Select(d=>d.v+(d.curse?"c":"")))} reinf {string.Join(",",S.reinf)} seal {S.seal} rerolls {S.rerolls}");
  for (int c=0;c<S.cols.Count;c++) Console.WriteLine($" col{c} held={R.Held(S,c)} "+string.Join(" ", S.cols[c].Select(m=>$"{m.t}:{m.hp}/{m.max} a{m.atk} e{m.every} cd{m.cd} ar{m.armor} rune{m.rune} ban{m.ban} sh{m.shield} mode{m.mode}")));
  int n=S.dice.Count; foreach (int t in Enumerable.Range(-2, S.cols.Count+2)) { var a=Enumerable.Repeat(t,n).ToArray(); var r=bot.Sim(S,a,false,123,true); Console.WriteLine($"  all->{t}: v={r.v:0.0} dealt={r.dealt} kills={r.kills} loss={r.hpLoss} fut={bot.Future(r.T):0.0} ev="+string.Join(" ", r.pev.Select(e=>e.k+(e.t!=null?":"+e.t:"")))); }
}}}
