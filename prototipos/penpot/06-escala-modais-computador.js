const S=storage,c=S.c;const ids=[];
let b=S.mob('Celular · Quem cobre',900,'Escala','Escala');S.escala(b);let y=S.over(b,'Quem fica?',470);ids.push(b.id);
S.txt(b,'Domingo, 27 de dezembro, 07 às 19',20,y+64,350,24,15,500,c.gray);
[['Sueli Prado','Já fica das 19 às 07'],['Joana Ribeiro','Livre'],['Rafael Menezes','Livre']].forEach(([n,d],k)=>{const yy=y+100+k*68;S.txt(b,n,20,yy+10,280,24,17,k===1?600:500,c.ink);S.txt(b,d,20,yy+35,280,20,14,500,c.gray);if(k===1){S.box(b,'marcado',342,yy+20,28,28,{fill:c.ink,r:14});S.icon(b,'check',348,yy+26,16,c.white,3);}else S.mark(b,342,yy+20);S.line(b,20,yy+68,350);});
S.txt(b,'Ela recebe um aviso para confirmar.',20,y+330,350,24,14,500,c.gray,'center');S.btn(b,'Escolher Joana',20,y+390,350,52,'primary');
b=S.mob('Celular · Novo turno',1350,'Escala','Escala');S.escala(b);y=S.over(b,'Novo turno',560);ids.push(b.id);
S.field(b,20,y+76,350,'Quem','Joana Ribeiro',{drop:true});S.field(b,20,y+170,350,'Dia','Quinta, 21 de janeiro',{drop:true});S.field(b,20,y+264,167,'Começa','07:00',{drop:true});S.field(b,203,y+264,167,'Termina','09:00',{drop:true});S.field(b,20,y+358,350,'Repetir','Não repete',{drop:true});S.btn(b,'Salvar turno',20,y+480,350,52,'primary');
b=S.desk('Computador · Escala','Escala');ids.push(b.id);
S.icon(b,'left',516,102,24,c.ink);S.txt(b,'21 a 27 de dezembro',552,92,190,44,17,600,c.ink,'center');S.icon(b,'right',754,102,24,c.ink);S.btn(b,'Hoje',800,92,76,44,'rose');S.seg(b,1050,92,180,['Semana','Mês'],0);S.btn(b,'+ Turno',1250,92,150,44,'primary');
const gx=332,cw=152,gy=212,hh=26;['Seg 21','Ter 22','Qua 23','Qui 24','Sex 25','Sáb 26','Dom 27'].forEach((d,n)=>{if(n===5)S.box(b,'hoje',gx+n*cw+32,164,88,36,{fill:c.ink,r:18});S.txt(b,d,gx+n*cw,164,cw,36,16,600,n===5?c.white:c.ink,'center');});
for(let h=0;h<=24;h+=4){S.line(b,gx,gy+h*hh,cw*7);S.txt(b,String(h).padStart(2,'0')+':00',272,gy+h*hh-12,52,24,13,500,c.gray);}
const bl=(d,a,z,q,k)=>{const x=gx+d*cw+4,y=gy+a*hh+2,h=(z-a)*hh-4;S.box(b,'turno '+(q||'vago'),x,y,cw-8,h,k==='vago'?{fill:c.white,stroke:c.ink,sw:1.5,r:12}:{fill:k==='agora'?c.ink:'#EBD9D2',r:12});const t=k==='agora'?c.white:c.ink;S.txt(b,q||'Sem ninguém',x+12,y+8,cw-28,24,15,600,t);S.txt(b,k==='agora'?'Em turno':`${String(a).padStart(2,'0')} às ${String(z).padStart(2,'0')}`,x+12,y+32,cw-28,20,13,500,k==='agora'?c.field:c.soft);if(k==='vago')S.btn(b,'Escolher',x+12,y+h-56,cw-32,44,'primary');};
for(let d=0;d<7;d++){bl(d,0,7,'Sueli');d===6?bl(d,7,19,null,'vago'):bl(d,7,19,'Joana',d===5?'agora':'');bl(d,19,24,'Sueli');}
await S.fix();return ids;
