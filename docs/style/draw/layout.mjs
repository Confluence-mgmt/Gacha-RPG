// The two screens, once, for all three directions: what is where on the 1080 x 2340 canvas (design add-on 5.3 and 6.1).
// The drawings read it and Unity reads it (client/Assets/Game/StyleLab/Resources/StyleLab/*.layout.json). Run: node layout.mjs
// at: how a rectangle moves on another screen. top, bottom (Home) or fight (the block under the field). Words come from strings/, see text ids.
import fs from 'node:fs'; import path from 'node:path'; import {fileURLToPath} from 'node:url';
const E=(id,kind,rect,o={})=>({id,kind,rect,...o});
const T=(id,rect,text,role,o={})=>({id,kind:'text',rect,text,role,...o});
export function home(){const L=[E('Place','art',[0,0,1080,2340],{pic:'place_home',fit:'cover'}),E('Ring','art',[90,560,860,860],{pic:'halo'}),E('Swirl/Back','art',[58,730,924,860],{pic:'swirl0'}),E('Figure','art',[36,302,924,1294],{pic:'figure',hit:[250,700,400,780],answer:'voice'}),E('Swirl/Front','art',[58,730,924,860],{pic:'swirl1'})];
 // top bar 140 to 250
 L.push(E('Top/Player','box',[24,140,400,110],{plate:'panel',fill:'panel'}),T('Top/Player/Name',[48,150,250,54],'Apprentice','body'),T('Top/Player/Rank',[290,150,112,54],'Rank 24','smallRight'),E('Top/Player/Xp','box',[48,206,352,26],{plate:'bar'}),E('Top/Player/Xp/Fill','art',[54,212,214,14],{bar:'positive'}));
 L.push(E('Top/Energy','box',[436,140,236,110],{plate:'panel',fill:'panel'}),E('Top/Energy/Icon','box',[444,148,84,92],{pic:'energy',painted:1}),T('Top/Energy/Number',[524,152,126,52],'86/120','numberRight'),E('Top/Energy/Bar','box',[532,206,122,26],{plate:'bar'}),E('Top/Energy/Bar/Fill','art',[538,212,78,14],{bar:'reward'}));
 L.push(E('Top/Crystals','box',[684,140,236,110],{plate:'panel',fill:'panel',hit:[684,140,236,124],part:'counter'}),E('Top/Crystals/Icon','box',[692,150,84,88],{pic:'gem',painted:1}),T('Top/Crystals/Number',[766,168,130,54],'3,450','numberRight'));
 L.push(E('Top/Menu','box',[932,140,124,110],{plate:'button',fill:'button',hit:[932,140,124,124],part:'icon-button'}),E('Top/Menu/Icon','box',[952,152,84,84],{pic:'menu',painted:1}));
 // one event card 280 to 460
 L.push(E('Event','box',[24,280,364,180],{plate:'panel',fill:'panelDark',hit:[24,280,364,180],part:'banner-card'}),E('Event/Picture','art',[36,292,340,156],{pic:'event'}),T('Event/Title',[40,384,340,56],'The First Bell','event'),E('Event/Flag','mark',[24,268,232,52],{plate:'flag'}),T('Event/Flag/Text',[36,270,190,48],'3 days left','flag'));
 // three small ways 280 to 620
 ['Mail:mail','Missions:missions','News:news'].forEach((s,i)=>{const [n,p]=s.split(':'),y=280+i*116;L.push(E(n,'box',[924,y,132,108],{plate:'button',fill:'button',hit:[922,264+i*125,136,124],part:'icon-button'}),E(n+'/Icon','box',[954,y-8,72,72],{pic:p,painted:1}),T(n+'/Label',[926,y+62,128,40],n,'side'));});
 L.push(E('Missions/Mark','mark',[1012,388,48,48],{plate:'dot'}),T('Missions/Mark/Count',[1012,388,48,48],'3','flag'));
 // the three ways to play 1500 to 1980
 L.push(E('Raid','box',[22,1654,304,304],{plate:'medal',fill:'physical',hit:[22,1650,300,330],part:'second-button'}),E('Raid/Picture','box',[73,1662,202,202],{pic:'raid',painted:1}),E('Raid/Plate','box',[28,1866,300,112],{plate:'ribbon'}),T('Raid/Label',[40,1868,276,62],'Raid','section'),T('Raid/Count',[40,1924,276,44],'2 rooms open','ribbon'),E('Raid/Mark','mark',[266,1644,60,60],{plate:'dot'}),T('Raid/Mark/Count',[266,1644,60,60],'2','markBig'));
 L.push(E('Arena','box',[754,1654,304,304],{plate:'medal',fill:'defense',hit:[758,1650,300,330],part:'second-button'}),E('Arena/Picture','box',[805,1662,202,202],{pic:'arena',painted:1}),E('Arena/Plate','box',[752,1866,300,112],{plate:'ribbon'}),T('Arena/Label',[764,1868,276,62],'Arena','section'),T('Arena/Count',[764,1924,276,44],'Season 1','ribbon'));
 L.push(E('Play','box',[330,1500,420,480],{pic:'bell',painted:1,hit:[340,1500,400,480],part:'main-button',swing:1}),T('Play/Label',[390,1690,300,116],'Play','play'),E('Play/Cost/Icon','box',[460,1800,64,64],{pic:'energy',painted:1}),T('Play/Cost',[524,1804,90,56],'10','cost'));
 // five places of the island on a slight curve 2040 to 2240
 L.push(E('Tabs/Base','art',[0,2026,1080,314],{plate:'base',fill:'panelDark',part:'bottom-bar'}));
 [['Guild','guild',2084],['Equip','equip',2068],['Home','home',2040],['Units','units',2068],['Summon','summon',2084]].forEach(([n,p,y],i)=>{const x=24+i*206.4,on=n==='Home';
  L.push(E('Tabs/'+n,'box',[Math.round(x)+(on?0:6),y,on?206:194,2240-y],{...(on?{plate:'button',fill:'chosen',on:1}:{plate:'none'}),hit:[Math.round(x),y,206,2240-y],part:'tab',painted:1}),E('Tabs/'+n+'/Icon','box',[Math.round(x+103-(on?74:67)),y+(on?-6:-4),on?148:134,on?148:134],{pic:p,painted:1}),T('Tabs/'+n+'/Label',[Math.round(x)+8,2192,190,46],n,on?'tabOn':'tab'));});
 return L.map(e=>({...e,at:e.pic&&e.fit?'fill':(e.rect[1]<700&&e.kind!=='art'||/^Event/.test(e.id)||/^Top/.test(e.id)?'top':e.id==='Figure'||e.id==='Ring'||/^Swirl/.test(e.id)?'figure':'bottom')}));}
export const PARTY=[{hp:4820,hpk:.82,sk:.9,rings:1,word:'{name:arts}',st:['st_atk','st_speed'],el:'fire'},{hp:6135,hpk:.64,sk:.55,rings:2,word:'{name:true_arts}',st:['st_def','st_atk','st_heal'],el:'water'},{hp:5270,hpk:.94,sk:.30,rings:0,st:['st_heal'],el:'light'},{hp:1190,hpk:.17,sk:.8,rings:0,low:1,st:['st_burn','st_def'],el:'earth'}];
const ITEMS=[['blade','physical',0,'foe'],['shield','defense',0,'self'],['staff','magic',5,'foe'],['boots','support',0,'self'],['lantern','heal',12,'all'],['bow','physical',0,'foe'],['potion','heal',0,'all'],['drum','support',21,'all'],['ring','magic',8,'foe'],['cloak','defense',16,'self'],['book','magic',0,'foe'],['horn','physical',30,'foe']];
export function battle(){const L=[E('Place','art',[0,0,1080,1200],{pic:'place_field',fit:'cover',at:'fill'}),
  E('Boss','art',[-46,372,680,680],{pic:'giant',at:'field'})];
 [[560,716,1],[772,664,0],[622,884,3],[838,834,2]].sort((a,b)=>a[1]-b[1]).forEach(([x,y,i])=>L.push(E('Fighter '+(i+1),'art',[x,y,240,240],{pic:'fighter'+i,at:'field'})));
 // numbers: few, joined, each kind has its own sign
 L.push(E('Burst','art',[250,560,360,360],{pic:'burst',at:'field'}));
 L.push(T('Hits/Weak',[400,470,300,50],'Weak','weak',{at:'field',free:1}),T('Hits/Weak/Number',[350,508,400,108],'12,480','hit',{at:'field',free:1}),T('Hits/Small',[380,850,170,64],'864','hitSmall',{at:'field',free:1}),T('Hits/Heal',[880,628,180,60],'+320','heal',{at:'field',free:1}));
 // top strip 140 to 220
 L.push(E('Loot','box',[24,140,352,80],{plate:'panel',fill:'panelDark',at:'top'}),E('Loot/Chest','box',[34,144,76,72],{pic:'chest',painted:1,at:'top'}),T('Loot/Chests',[114,152,54,56],'2','lootNumber',{at:'top'}),E('Loot/Coin','box',[172,146,68,68],{pic:'coin',painted:1,at:'top'}),T('Loot/Gold',[246,152,116,56],'1,450','lootNumber',{at:'top'}));
 L.push(E('Speed','box',[808,140,120,80],{plate:'button',fill:'button',hit:[800,140,126,124],part:'switch',at:'top'}),E('Speed/Lamp','mark',[900,198,38,38],{plate:'ring',on:1,at:'top'}),T('Speed/Label',[818,150,100,60],'x2','speed',{at:'top'}));
 L.push(E('Pause','box',[940,140,116,80],{plate:'button',fill:'button',hit:[932,140,124,124],part:'icon-button',at:'top'}),E('Pause/Icon','box',[970,148,56,62],{pic:'pause',painted:1,at:'top'}));
 // over the boss strip: one line that helps, and Auto
 L.push(E('Hint','box',[24,1104,300,66],{plate:'panel',fill:'panelDark'}),E('Hint/Icon','box',[34,1108,58,58],{pic:'water',painted:1}),T('Hint/Text',[98,1110,216,54],'Weak to Water','hint'));
 L.push(E('Auto','box',[840,1094,216,84],{plate:'button',fill:'chosen',on:1,hit:[840,1054,216,130],part:'switch'}),E('Auto/Lamp','mark',[1024,1076,38,38],{plate:'ring',on:1}),E('Auto/Icon','box',[854,1102,66,66],{pic:'auto',painted:1}),T('Auto/Label',[922,1104,122,62],'Auto','auto'));
 // boss strip 1190 to 1330
 L.push(E('Desk','art',[0,1196,1080,1144],{plate:'desk',fill:'panelDark'}),E('Strip','art',[0,1190,1080,146],{plate:'strip',fill:'panelDark'}));
 PARTY.forEach((u,i)=>{const x=24+i*261,ready=u.rings>0,y=1340-(ready?8:0),n='Card '+(i+1);
  L.push(E(n,'box',[x,y,249,360],{plate:'face',fill:'panelDark',on:ready?1:0,low:u.low||0,hit:[x-3,1338,255,366],part:'unit-card'}),E(n+'/Face','art',[x+10,y+10,229,190],{pic:'face'+i}),E(n+'/Element','mark',[x+190,y-4,62,62],{pic:u.el,painted:1}));
  // what the card can do now, over the shoulders and never over a face: one band, a pointed band with a star, or how far it still is
  if(u.word)L.push(E(n+'/Glow','art',[x-30,y-30,309,420],{pic:'ready'+u.rings}));
  L.push(E(n+'/Tag','box',u.rings>1?[x+3,y+146,243,60]:u.rings?[x+22,y+150,205,54]:[x+66,y+160,117,44],{plate:'tag'+u.rings,fill:u.rings>1?'main':u.rings?'panelDark':'waiting'}),T(n+(u.word?'/Word':'/Filled'),u.rings?[x+(u.rings>1?14:22),y+152,u.rings>1?221:205,50]:[x+66,y+160,117,44],u.word||Math.round(u.sk*100)+'%',u.word?'arts':'filled'));
  u.st.forEach((s,k)=>L.push(E(n+'/Status '+(k+1),'box',[x+12+k*45,y+206,42,42],{pic:s,painted:1})));
  L.push(T(n+'/Health',[x+140,y+204,92,46],String(u.hp).replace(/(\d)(\d{3})$/,'$1,$2'),u.low?'hpLow':'hp'),E(n+'/HealthBar','box',[x+12,y+252,225,30],{plate:'bar'}),E(n+'/HealthBar/Fill','art',[x+18,y+258,Math.round(213*u.hpk),18],{bar:u.low?'alarm':'hp'}),E(n+'/SkillBar','box',[x+12,y+284,225,24],{plate:'bar'}),E(n+'/SkillBar/Fill','art',[x+18,y+290,Math.round(213*u.sk),12],{bar:'skill'}));
  for(let k=0;k<3;k++)L.push(E(n+'/Ring '+(k+1),'box',[x+56+k*48,y+310,42,42],{plate:'ring',on:k<u.rings?1:0}));});
 // over the cards, so that no flame of a card covers a word
 L.push(E('Strip/Medal','box',[8,1186,140,140],{plate:'medal',fill:'panelDark'}),E('Strip/Element','box',[26,1202,104,104],{pic:'fire',painted:1}),T('Strip/Name',[156,1204,420,48],'Fire Giant','boss'),T('Strip/Lives',[800,1204,252,48],'2 bars left','bossRight'),
  E('Strip/Health','box',[152,1250,904,34],{plate:'bar'}),E('Strip/Health/Fill','art',[159,1257,602,20],{bar:'bossHp'}),E('Strip/Health/Lost','art',[761,1257,64,20],{bar:'lost'}));
 for(let i=0;i<5;i++)L.push(E('Strip/Orb '+(i+1),'box',[154+i*42,1287,38,38],{plate:'ring',on:i<3?1:0}));
 L.push(T('Strip/Break',[368,1286,114,42],'Break','break'),E('Strip/BreakBar','box',[490,1291,566,32],{plate:'bar'}),E('Strip/BreakBar/Fill','art',[497,1298,412,18],{bar:'breakBar'}));
 ITEMS.forEach(([p,kind,cd,tg],k)=>{const x=24+(k%4)*261,y=1710+Math.floor(k/4)*168,n='Item '+(k+1);
  L.push(E(n,'box',[x,y,249,156],{plate:'item',fill:cd?'waiting':kind,dim:cd?1:0,hit:[x-3,y-4,255,164],part:'item-button'}));if(cd)L.push(E(n+'/Cooldown','art',[x+8,y+8+Math.round(140*Math.min(.85,cd/34)),233,140-Math.round(140*Math.min(.85,cd/34))],{bar:kind,cool:1}));
  L.push(E(n+'/Picture','box',[x+(cd?10:50),y+3,150,150],{pic:p,painted:1,dim:cd?1:0}),E(n+'/Target','mark',[x+4,y+4,50,50],{pic:'target_'+tg,painted:1,dim:0}));if(cd)L.push(T(n+'/Seconds',[x+150,y+44,86,72],String(cd),'seconds'));});
 return L.map(e=>({at:'fight',...e}));}
/** what the menu button opens: which direction, which screen. Only in the lab, so it is in no picture. */
export function chooser(){const L=[E('Board','box',[90,640,900,1100],{plate:'panel',fill:'panelDark'}),T('Board/Title',[140,680,800,80],'Which look?','section')];
 [['Bell Foundry','a'],['Sky Chart','b'],['Island Festival','c']].forEach(([n,k],i)=>L.push(E('Look '+k,'box',[140,790+i*170,800,140],{plate:'button',fill:'button',hit:[140,790+i*170,800,140],part:'button'}),T('Look '+k+'/Label',[180,820+i*170,720,80],n,'section')));
 [['Home','home'],['Battle','battle']].forEach(([n,k],i)=>L.push(E('Screen '+k,'box',[140+i*410,1320,390,140],{plate:'button',fill:'chosen',on:1,hit:[140+i*410,1320,390,140],part:'button'}),T('Screen '+k+'/Label',[160+i*410,1350,350,80],n,'auto')));
 L.push(E('Close','box',[140,1550,800,140],{plate:'button',fill:'button',hit:[140,1550,800,140],part:'button'}),T('Close/Label',[180,1580,720,80],'Close','section'));
 return L.map(e=>({...e,at:'center'}));}
const here=path.dirname(fileURLToPath(import.meta.url));
export const OUT=path.join(here,'../../../client/Assets/Game/StyleLab/Resources/StyleLab');
export const write=()=>{for(const [n,f] of [['home',home],['battle',battle],['chooser',chooser]])fs.writeFileSync(path.join(OUT,n+'.layout.json'),'{"screen":"'+n+'","canvas":[1080,2340],"elements":[\n'+f().map(e=>JSON.stringify(e)).join(',\n')+'\n]}\n');};
if(process.argv[1]===fileURLToPath(import.meta.url))write();
