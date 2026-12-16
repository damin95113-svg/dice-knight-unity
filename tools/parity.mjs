// node tools/parity.mjs > tools/parity_js.txt — 웹판 RNG·맵 생성 덤프 (RulesTest.Parity가 같은 형식으로 비교)
import fs from 'fs';import vm from 'vm';
const html=fs.readFileSync(new URL('../../dice-knight/index.html',import.meta.url),'utf8');
const code=html.match(/<script id="logic">([\s\S]*?)<\/script>/)[1];
const ctx=vm.createContext({});vm.runInContext(code+';globalThis.X={newGame,startStage,d6,power,mk}',ctx);const X=ctx.X;
const out=[];
for(let seed=1;seed<=40;seed++){
 const R={seed};out.push('r'+seed+' '+Array.from({length:50},()=>X.d6(R)).join(''));
 const S=X.newGame(seed*7919);
 for(let st=0;st<6;st++){S.stage=st;X.startStage(S);
  out.push(`s${seed}/${st} `+S.cols.map(c=>c.map(m=>`${m.t}:${m.hp}:${m.atk}:${m.cd}:${m.rune}`).join(',')).join('|')+' R '+S.reinf.join(',')+' D '+S.dice.map(d=>d.v).join(''))}}
// 반올림 경계: 3+3 페어 → 9, 3+3+1? 페어(3,3)+1=7*1.5=10.5 → 11
const T=X.newGame(1);T.relics=[];T.dice=[{v:3,at:0},{v:3,at:0},{v:1,at:0}];out.push('round '+X.power(T,0).val);
process.stdout.write(out.join('\n')+'\n');
