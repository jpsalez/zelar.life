const S=storage,c=S.c;await S.page('Mais');
const b=S.mob('Celular · Mais',0,'Mais','Mais',false);
[['Plano de cuidados','clip'],['Ficha','user'],['Família e cuidadores','users'],['Passagem de turno','swap'],['Reposição','cart'],['Relatório','file']].forEach(([t,i],n)=>{const y=124+n*60;S.icon(b,i,20,y+19,22,c.ink,1.8);S.txt(b,t,58,y,270,60,17,500,c.ink);S.icon(b,'right',346,y+20,20,c.gray);S.line(b,20,y+60,350);});
S.txt(b,'Carla Menezes',20,520,220,26,17,600,c.ink);S.txt(b,'Fora de turno',20,546,220,22,14,500,c.gray);S.btn(b,'Iniciar turno',228,522,142,44,'second');S.btn(b,'Minha conta',20,596,169,44,'rose');S.btn(b,'Sair',201,596,169,44,'rose');
