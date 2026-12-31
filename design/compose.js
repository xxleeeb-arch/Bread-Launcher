(async()=>{
const page=figma.currentPage,logo=await figma.getNodeByIdAsync('1:28'),wall=await figma.getNodeByIdAsync('1:157')
if(!logo||logo.type!=='FRAME'||!wall||wall.type!=='RECTANGLE')return {error:'sources',type:logo?.type}
for(let style of ['Regular','Bold'])await figma.loadFontAsync({family:'Roboto Flex',style})
const ids=[],paint=(c,opacity=1)=>[{type:'SOLID',color:figma.util.rgb(c),opacity}]
function put(n,p,x,y,name){p.appendChild(n);n.name=name;n.x=x;n.y=y;ids.push(n.id);return n}
function box(p,x,y,w,h,c,r=12,a=1,name="Surface",node=figma.createFrame()){let n=put(node,p,x,y,name);n.resize(w,h);n.fills=c?paint(c,a):[];n.cornerRadius=r;return n}
function label(p,x,y,s,c,size=16,bold=false){let t=put(figma.createText(),p,x,y,s);t.fontName={family:"Roboto Flex",style:bold?"Bold":"Regular"};t.fontSize=size;t.characters=s;t.fills=paint(c);return t}
const gold='#ffb74b',ink='#301c0e',cream='#fff8ed',dark='#211c1a',muted='#cfc3b9'
const btns=['Default','Hover','Pressed','Disabled','Loading','Success','Error'].map((state,i)=>{let b=box(page,-770,-510+60*i,200,50,[gold,'#ffcb71','#ef9734','#8a7f75',gold,'#86d897','#ff9377'][i],14,1,'State='+state,figma.createComponent());label(b,22,14,['Играть','Играть','Играть','Недоступно','Проверяем…','Готово','Повторить'][i],ink,18,true);return b})
const set=figma.combineAsVariants(btns,page);set.name="Launch";ids.push(set.id)
const nav=['Главная','Сборки','Каталог','Скины','Серверы','Друзья','Новости','Загрузки','Аккаунты','Диагностика','Настройки']
const rows=[[],['Vanilla   ·   26.4.1','Создать сборку','Импорт .mrpack'],['Поиск по названию','Fabric API','Версии и зависимости'],[],['Добавить сервер','Адрес и порт','Избранное'],['Добавить друга','Имя игрока','Личные заметки'],['Minecraft: Java Edition 26.4.1','28 декабря 2026','Открыть источник'],['Очередь','Пауза   /   Продолжить','Повторить загрузку'],['Войти через Microsoft','Сменить аккаунт','Официальные плащи'],['latest.log','Crash reports','Экспорт отчёта'],['Тема      Тёмная  /  Светлая  /  Системная','Liquid Glass   ·   65%','Обои и шрифт','Java и память','Приватность и обновления'],['Название','Minecraft   ·   26.4.1','Загрузчик   ·   Vanilla','Сохранить'],['Имя сборки','Версия и загрузчик','Выделено памяти   ·   4 ГБ','Резервная копия'],['Fabric API','Версии для выбранной сборки','Обязательные зависимости','Установить'],['Получаем список версий…'],['Нет сборок','Создать сборку'],['Не удалось загрузить файл','Повторить'],['Нет сети','Сохранённые данные']]
let screens=[],links=[]
function screen(i,k,title,light,glass){
 let c=light?ink:cream,bg=light?cream:dark,card=light?'#f3e7d6':'#372f2b',sub=light?'#705d4c':muted
 let f=box(page,Math.floor(k%4)*1200,Math.floor(k/4)*800,1120,720,bg,20,1,title+' / '+(light?'Light':'Dark')+(glass?' • Glass':' • Solid'));screens.push(f)
 let image=box(f,210,0,910,720,null,0);image.fills=wall.fills
 box(f,210,0,910,720,i?bg:'#110d12',0,i?(glass?.85:1):.23)
 const brand=put(logo.clone(),f,18,18,'Bread');brand.resize(42,42)
 label(f,70,26,"Bread",c,24,true)
 nav.forEach((s,j)=>{let b=box(f,14,86+j*51,182,43,i===j?gold:null);label(b,18,11,s,i===j?ink:c,16,true);if(i!==j)links.push([b,j])})
 function panel(x,y,w,h){let n=box(f,x,y,w,h,card,18,glass?.78:1);if(glass)n.effects=[{type:'BACKGROUND_BLUR',radius:20,visible:true}];return n}
 if(!i){let prof=panel(888,26,200,48);label(prof,18,14,'Войти в аккаунт',c,16,true);links.push([prof,8])
 let titleArea=box(f,242,300,480,184,'#120903',24,.38)
 label(titleArea,22,18,'Свежая сборка.\nТвой Minecraft',cream,47,true)
 label(titleArea,24,142,'Новости    /    Java Edition  26.4.1',cream,16)
 let bar=panel(242,586,846,102);label(bar,28,21,'Java Edition',sub,15);label(bar,28,46,'Выбрать сборку',c,22,true);let btn=put(btns[0].createInstance(),bar,622,26,'Играть');links.push([btn,8],[bar,1],[titleArea,6])
 }else{
 label(f,248,36,title,c,36,true)
 if(i===3){
 label(f,250,108,'Карандаш     Ластик     Заливка     Пипетка     ↶     ↷',c,17)
 let edit=panel(246,152,408,408),model=panel(674,152,410,408)
 for(let n=0;n<17;n++){box(edit,12+n*24,12,1,384,c,0,.12);box(edit,12,12+n*24,384,1,c,0,.12)}
 for(let [x,y,w,h,color] of [[4,1,4,4,gold],[4,5,4,6,'#608c81'],[2,5,2,6,gold],[8,5,2,6,gold],[4,11,4,5,'#53607c']])box(model,78+x*21,26+y*21,w*21,h*21,color,1)
 label(edit,24,180,'PNG   ·   64 × 64',c,18,true);label(model,86,370,'Classic    /    Slim      •      Поза',c)
 label(f,252,588,'Основа     Внешний слой     Сетка     Зеркало',c)
 label(f,252,636,'Импорт PNG      Библиотека      Сохранить      Экспорт PNG      Плащ',c,17,true)
 }else rows[i].forEach((s,j)=>{let b=panel(246,110+j*86,834,70);label(b,24,22,s,c,19,true);if(i===1||i===2||i===11||i===15)links.push([b,i===1?(j===0?12:11):i===2?13:i===11?1:11])})
 }}
;[...nav,'Создание сборки','Параметры сборки','Проект и версии','Загрузка','Пустой список','Ошибка','Без сети'].forEach((s,i)=>screen(i,i,s,false,true))
;[1,2,3].forEach(n=>{for(let i of [0,3])screen(i,screens.length,nav[i],n!==1,n===2)})
for(let [n,i] of links)if(screens[i])await n.setReactionsAsync([{trigger:{type:'ON_CLICK'},actions:[{type:'NODE',destinationId:screens[i].id,navigation:'NAVIGATE',transition:null,preserveScrollPosition:false}]}])
figma.viewport.scrollAndZoomIntoView([screens[0]])
return {screens:screens.map(s=>s.id),links:links.length,set:set.id,ids}
})().then(()=>figma.closePlugin()).catch(e=>figma.closePlugin(String(e)))
