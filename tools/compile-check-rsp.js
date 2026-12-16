// tools/compile-check.sh 가 쓰는 도우미: Unity 의 rsp 에서 출력 경로를 바꾸고 없어진 소스를 빼며,
// Unity 가 아직 임포트하지 않은 새 .cs (Assets/Scripts 아래, Editor 폴더 제외)는 더한다.
const fs=require("fs"),path=require("path");const [src,dir]=process.argv.slice(2);
const lines=fs.readFileSync(src,"utf8").split(/\r?\n/);const out=[];const dropped=[];const known=new Set();
for(const l of lines){
  if(/^"?-(out|refout|doc|generatedfilesout)/i.test(l)) continue;
  const m=l.match(/^"?(Assets.*\.cs)"?$/);
  if(m){const p=m[1].split("\\").join("/");if(!fs.existsSync(p)){dropped.push(m[1]);continue;}known.add(p);}
  out.push(l);
}
const added=[];
(function walk(d){for(const e of fs.readdirSync(d,{withFileTypes:true})){const p=d+"/"+e.name;
  if(e.isDirectory()){if(e.name!=="Editor")walk(p);}
  else if(p.endsWith(".cs")&&!known.has(p)){out.push('"'+p.split("/").join("\\")+'"');added.push(p);}}})("Assets/Scripts");
out.push('-out:"'+dir+'/AC.dll"');
fs.writeFileSync(dir+"/ac.rsp",out.join("\n"));console.log("dropped",dropped,"added",added);
