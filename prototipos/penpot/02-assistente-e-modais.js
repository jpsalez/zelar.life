const S=storage,c=S.c;
S.said=(b,s,y,w,h=44,W=390)=>{S.box(b,'fala da pessoa',W-20-w,y,w,h,{fill:c.rose,r:22});S.txt(b,s,W-20-w+18,y,w-30,h,16,500,c.ink);};
S.saved=(b,x,y,w,ico,t,d,act)=>{S.box(b,'cartão '+t,x,y,w,68,{fill:c.white,stroke:c.rule,r:16});S.icon(b,ico,x+16,y+24,20,c.done);S.txt(b,t,x+48,y+11,w-165,24,16,600,c.ink);S.txt(b,d,x+48,y+35,w-160,20,14,500,c.gray);S.btn(b,act,x+w-112,y+12,100,44,'second');};
S.chat=(name,x)=>{const b=S.board(name,x,0,390,844,c.linen);S.txt(b,'Assistente',68,10,150,44,18,600,c.ink);S.icon(b,'left',20,20,24,c.ink);S.btn(b,'Emergência',232,10,138,44,'red','siren');S.line(b,0,64,390);S.composer(b,20,772,350);return b;};
// 1: almoço atrasado
let b=S.chat('Celular · Assistente, almoço atrasado',450);const ids=[b.id];
S.said(b,'Dei comida agora, às 14h',88,222);
S.saved(b,20,152,350,'check','Almoço feito, 14:00','Previsto para 12:00','Desfazer');
S.txt(b,'Por que atrasou?',20,240,350,28,17,600,c.ink);
S.btn(b,'Estava dormindo',20,278,150,44,'chip');S.btn(b,'Não quis na hora',180,278,154,44,'chip');S.btn(b,'Esqueci',20,332,92,44,'chip');S.btn(b,'Outro motivo',122,332,126,44,'chip');
S.said(b,'Estava dormindo. Ela sempre cochila antes do almoço',408,270,68);
S.txt(b,'Motivo guardado no registro.',20,496,350,28,16,500,c.ink);
S.saved(b,20,536,350,'bulb','Aprendi sobre ela','Cochila antes do almoço','Desfazer');
// 2: escala
b=S.chat('Celular · Assistente, escala',900);ids.push(b.id);
S.said(b,'Dia 21, das 7 às 9, quem fica é a Joana',88,320);
S.txt(b,'Confere para mim?',20,152,350,28,17,600,c.ink);
S.box(b,'cartão turno',20,190,350,212,{fill:c.white,stroke:c.rule,r:20});
S.txt(b,'Joana Ribeiro',40,208,300,28,20,600,c.ink);
S.txt(b,'Quinta, 21 de janeiro',40,240,300,24,16,500,c.ink);S.txt(b,'07:00 às 09:00',40,266,300,24,16,500,c.ink);
S.txt(b,'Este horário está sem ninguém hoje.',40,294,310,22,14,500,c.gray);
S.btn(b,'Confirmar',40,334,149,48,'primary');S.btn(b,'Mudar',201,334,149,48,'second');
S.said(b,'Confirmar',426,112);
S.saved(b,20,490,350,'check','Joana na escala','21 de janeiro, 07 às 09','Ver');
S.txt(b,'Avisei a Joana para ela confirmar.',20,570,350,28,16,500,c.ink);
// modais
S.sheet=(name,x,title,h)=>{const b=S.hojeBase(name,x);S.now(b,20,142,350,149);S.box(b,'véu',0,0,390,844,{fill:c.veil,op:.4});const y=844-h;S.box(b,'folha',0,y,390,h+30,{fill:c.linen,r:24});S.txt(b,title,20,y+16,290,44,22,600,c.ink);S.box(b,'botão fechar',326,y+16,44,44);S.icon(b,'x',350,y+28,20,c.ink);b.clipContent=true;return [b,y];};
let y;[b,y]=S.sheet('Celular · Registrar',1350,'O que aconteceu?',516);ids.push(b.id);
['Remédio','Refeição','Banho','Pressão, glicemia e outros sinais','Sono','Exercício','Queda ou outra ocorrência'].forEach((t,n)=>{const yy=y+76+n*56;S.txt(b,t,20,yy,300,56,17,500,c.ink);S.icon(b,'right',346,yy+18,20,c.gray);if(n<6)S.line(b,20,yy+56,350);});
[b,y]=S.sheet('Celular · Não fiz',1800,'O que não foi feito?',560);ids.push(b.id);
[['Losartana 50 mg',true],['Metformina 850 mg',false],['Café da manhã',false]].forEach(([t,on],n)=>{const yy=y+72+n*50;S.txt(b,t,20,yy,280,50,17,on?600:500,c.ink);if(on){S.box(b,'marcado',342,yy+11,28,28,{fill:c.ink,r:14});S.icon(b,'check',348,yy+17,16,c.white,3);}else S.mark(b,342,yy+11);S.line(b,20,yy+50,350);});
S.txt(b,'Por quê?',20,y+238,200,28,17,600,c.ink);
S.btn(b,'Recusou',20,y+276,102,44,'chip');S.btn(b,'Dormindo',132,y+276,108,44,'chip');S.btn(b,'Passou mal',250,y+276,120,44,'chip');S.btn(b,'Acabou o remédio',20,y+330,168,44,'chip');S.btn(b,'Outro motivo',198,y+330,130,44,'chip');
S.btn(b,'Salvar',20,y+480,350,52,'primary');S.txt(b,'As outras duas continuam para fazer.',20,y+436,350,28,14,500,c.gray,'center');
[b,y]=S.sheet('Celular · Resolver atrasadas',2250,'1 atrasada',290);ids.push(b.id);
S.txt(b,'Omeprazol 20 mg',20,y+76,350,28,18,600,c.ink);S.txt(b,'Era para 07:00, em jejum',20,y+104,350,24,15,500,c.gray);
S.btn(b,'Fiz',20,y+150,169,52,'fiz');S.btn(b,'Não fiz',201,y+150,169,52,'second');S.txt(b,'"Fiz" pergunta a que horas foi.',20,y+214,350,24,14,500,c.gray,'center');
// tudo em dia
b=S.hojeBase('Celular · Tudo em dia',2700);ids.push(b.id);
S.txt(b,'Tudo em dia',20,152,350,32,22,600,c.ink);S.txt(b,'Próxima às 08:30',20,184,350,24,16,500,c.gray);S.line(b,20,224,350);
S.row(b,20,225,350,'08:30','Medir pressão');S.row(b,20,274,350,'09:00','Banho');S.row(b,20,323,350,'12:00','Almoço');S.row(b,20,372,350,'14:00','Colírio, 1 gota em cada olho');
S.txt(b,'6 feitas',20,421,200,52,16,500,c.gray);S.icon(b,'down',346,437,20,c.gray);
S.box(b,'aviso desfazer',20,632,350,56,{fill:c.ink,r:16});S.txt(b,'3 registradas, 08:04',40,632,190,56,16,500,c.white);S.txt(b,'Desfazer',250,632,100,56,16,700,c.peach,'right');
S.composer(b,20,702,350);S.tabs(b,'Hoje');
return ids;
