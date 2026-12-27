const S=storage,c=S.c;
S.fix=async()=>{const ts=penpotUtils.findShapes(s=>s.type==='text',penpot.root);const f=ts.map(t=>t.fontSize);ts.forEach((t,i)=>{t.fontSize=String(+f[i]+1);});await penpot.waitForLayoutUpdate(8000).catch(()=>{});ts.forEach((t,i)=>{t.fontSize=f[i];});return ts.length;};
await S.fix();
const v=penpot.root.children.find(b=>b.name==='Celular · Avisos, vazio');v.children.filter(x=>x.name==='há avisos').forEach(x=>x.remove());
await S.page('Escala');
S.escala=b=>{S.btn(b,'Mês',206,66,64,44,'rose');S.btn(b,'+ Turno',278,66,92,44,'second');
const dias=[['Hoje','26 dez',[['Joana','07 às 19, em turno'],['Sueli','19 às 07']]],['Dom','27 dez',[[null,'07 às 19'],['Sueli','19 às 07']]],['Seg','28 dez',[['Joana','07 às 19'],['Sueli','19 às 07']]],['Ter','29 dez',[['Joana','07 às 19']]]];let y=128;
dias.forEach(([d,n,ts],k)=>{if(k)S.line(b,20,y-6,350);S.txt(b,d,20,y+6,60,24,16,600,c.ink);S.txt(b,n,20,y+30,60,20,14,500,c.gray);ts.forEach(([q,h])=>{if(y+64>696)return;if(q){S.txt(b,q,92,y+6,200,24,16,600,c.ink);S.txt(b,h,92,y+30,220,20,14,500,c.gray);S.icon(b,'right',346,y+18,20,c.gray);}else{S.box(b,'horário vago',84,y,286,62,{fill:c.white,stroke:c.ink,sw:1.5,r:16});S.txt(b,'Sem ninguém',100,y+8,150,24,16,600,c.ink);S.txt(b,h,100,y+32,150,20,14,500,c.gray);S.btn(b,'Escolher',256,y+9,102,44,'primary');}y+=68;});y+=12;});};
let b=S.mob('Celular · Escala',0,'Escala','Escala');S.escala(b);const ids=[b.id];
b=S.mob('Celular · Escala, mês',450,'Dezembro','Escala');S.btn(b,'Lista',200,66,70,44,'rose');S.btn(b,'+ Turno',278,66,92,44,'second');
['S','T','Q','Q','S','S','D'].forEach((d,n)=>S.txt(b,d,20+n*50,126,50,24,13,600,c.gray,'center'));
const vago=[27];for(let d=1;d<=31;d++){const p=d+0,col=p%7,row=Math.floor(p/7),x=20+col*50,y=154+row*62;if(d===27)S.box(b,'dia escolhido',x+5,y,40,40,{fill:c.ink,r:20});if(d===26)S.box(b,'hoje',x+5,y,40,40,{stroke:c.ink,sw:1.5,r:20});S.txt(b,String(d),x,y,50,40,16,d===27||d===26?700:500,d===27?c.white:c.ink,'center');if(vago.includes(d))S.box(b,'tem horário vago',x+22,y+44,6,6,{fill:c.ink,r:3});}
S.line(b,20,474,350);S.txt(b,'Domingo, 27',20,486,250,28,17,600,c.ink);
S.box(b,'horário vago',20,522,350,62,{fill:c.white,stroke:c.ink,sw:1.5,r:16});S.txt(b,'Sem ninguém',36,530,150,24,16,600,c.ink);S.txt(b,'07 às 19',36,554,150,20,14,500,c.gray);S.btn(b,'Escolher',256,531,102,44,'primary');S.txt(b,'Sueli',36,596,200,24,16,600,c.ink);S.txt(b,'19 às 07',36,620,200,20,14,500,c.gray);S.icon(b,'right',338,608,20,c.gray);ids.push(b.id);return ids;
