'use strict';
(() => {
  const $ = sel => document.querySelector(sel);
  const el = (tag, cls, text) => {
    const n=document.createElement(tag);
    if(cls) n.className=cls;
    if(text!=null)n.textContent=text;
    return n;
  };
  const host=window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.pixelday;
  const post=(type, options={})=>host && host.postMessage({type,...options});
  function replaceContents(root,...children){
    root.textContent='';
    root.append(...children);
  }
  const pad=x=>String(x).padStart(2,'0');
  const iso=d=>[d.getFullYear(),pad(d.getMonth()+1),pad(d.getDate())].join('-');
  const local=s=>new Date(s+'T12:00:00');
  const caps=t=>t[0].toUpperCase()+t.slice(1);
  const format=(s,p)=>local(s).toLocaleDateString('ru-RU',p);
  const full=s=>caps(format(s,{weekday:'long',day:'numeric',month:'long'}));
  const short=s=>format(s,{day:'numeric',month:'long'});
  const noun=n=>n+' '+(n%100>=11&&n%100<=14?'дел':n%10===1?'дело':[2,3,4].includes(n%10)?'дела':'дел');
  const icons={
    heart:'.###.###./#wwp#ppp#/#wppppwp#/#ppppppp#/.#ppppp#./..#ppp#../...#p#.../....#....',
    star:'.....#...../....#o#..../....#o#..../####owo####/#owooooooo#/.#ooooooo#./..#ooooo#../..#ooooo#../.#ooo#ooo#./.#oo#.#oo#./.###...###.',
    plus:'...#.../...#.../...#.../#######/...#.../...#.../...#...',
    minus:'#######',menu:'#######/......./#######/......./#######',down:'#.....#/.#...#./..#.#../...#...',
    close:'#.....#/.#...#./..#.#../...#.../..#.#../.#...#./#.....#',
    calendar:'..#...#../#########/#p#ppp#p#/#ppppppp#/#########/#wwwwwww#/#w#w#w#w#/#wwwwwww#/#w#w#www#/#########',
    trophy:'.#######./##ooooo##/#owooooo#/#o#ooo#o#/.##ooo##./...#o#.../....#..../...#o#.../..#####..',
    bin:'...###.../..#...#../#########/.#.....#./.#.#.#.#./.#.#.#.#./.#.#.#.#./.#.#.#.#./.#######.',
    ok:'.......#/......#./.....#../#...#.../.#.#..../..#.....',
    resize:'#########/#.......#/#.......#/#.......#/#.....#.#/#....#..#/#...#..##/#.....#.#/#########'
  };
  function icon(name,canvas=el('canvas'),outline=false,scale=2) {
    const rows=icons[name].split('/');
    canvas.width=rows[0].length*scale; canvas.height=rows.length*scale;
    const c=canvas.getContext('2d');
    const ink=outline?'#a493b3':name==='bin'?'#d97587':'#493956';
    rows.forEach((s,y)=>[...s].forEach((ch,x)=>{
      if(ch==='.'||outline&&ch!=='#')return;
      c.fillStyle=({w:'#fffdf5',o:'#ffdc80',p:'#ffb2c7'})[ch]||ink;
      c.fillRect(x*scale,y*scale,scale,scale);
    }));
    return canvas;
  }
  for(const node of document.querySelectorAll('[data-icon]'))icon(node.dataset.icon,node);
  function button(label,fn,child,cls) {
    const b=el('button',cls); b.type='button';b.title=label;b.setAttribute('aria-label',label);
    b.append(child==null?label:child); b.onclick=fn; return b;
  }
  const numbers=['01110/11011/11011/11011/11011/11011/01110','00110/01110/00110/00110/00110/00110/01111',
    '01110/11011/00011/00110/01100/11000/11111','11110/00011/00011/01110/00011/00011/11110',
    '00011/00111/01011/10011/11111/00011/00011','11111/11000/11000/11110/00011/00011/11110',
    '01110/11000/11000/11110/11011/11011/01110','11111/00011/00011/00110/01100/01100/01100',
    '01110/11011/11011/01110/11011/11011/01110','01110/11011/11011/01111/00011/00011/01110','00/00/11/00/00/11/00'];
  function drawClock(date) {
    const hour=date.getHours(),phase=hour<6||hour>=22?3:hour<11?0:hour<17?1:2;
    const text=pad(hour)+':'+pad(date.getMinutes());
    if($('#clock').title===text)return;
    document.documentElement.dataset.sky=phase;
    const c=$('#clock').getContext('2d'); c.clearRect(0,0,84,23);c.canvas.title=text;
    c.canvas.setAttribute('aria-label',text);
    for(const dy of [2,0]){
      c.fillStyle=phase===3?(dy?'#453960':'#fff6dd'):(dy?'#fff9f7':'#42395c');
      let offset=0;
      for(const ch of text){
        const glyph=numbers[ch===':'?10:Number(ch)].split('/');
        glyph.forEach((s,y)=>[...s].forEach((v,x)=>{if(v==='1')c.fillRect(offset+3*x,dy+3*y,3,3)}));
        offset+=glyph[0].length*3+4;
      }
    }
  }
  let planner,today,selected,month,folded=false,page='',manual=false,startup=false,report=false,systemLogin=false;
  let undo=null,undoTimer,happyTimer,joy=false,edit=null,previousLayout='';
  const field=$('#new'), list=$('#list');
  function drawPup(blink=false){
    const c=$('#pup').getContext('2d');c.clearRect(0,0,48,42);
    puppy(joy?'happy':!planner.due(today)?'sleep':blink?'blink':'normal',
      (x,y,w,h,color)=>{c.fillStyle=color;c.fillRect(x,y,w,h)});
    c.canvas.classList.toggle('happy',joy);$('#love').hidden=!joy;
  }
  function save() {
    const state=planner.serialize();
    if(host)post('save',{state});
    else try{localStorage.setItem('pixelday.preview',JSON.stringify(state))}catch{}
  }
  function layout(){
    const fixed=130+$('#progress').offsetHeight+$('#future').offsetHeight+$('#undo').offsetHeight+45;
    const height=folded?54:page?130+$('#page').scrollHeight:fixed+Math.min(292,Math.max(38,list.offsetHeight));
    const obj={height,minimum:folded?54:page?180:fixed+38,folded,temporary:!!page};
    const signature=JSON.stringify(obj);
    if(previousLayout===signature)return;
    previousLayout=signature;
    if(host)post('layout',obj);
    else {document.body.style.height=height+'px';document.body.style.width=folded?'188px':'100%'}
  }
  function showDay(day) {
    selected=day;page='';edit=null;folded=false;render();$('#scroll').scrollTop=0;field.focus();
  }
  function remove(item,done) {
    undo=planner.remove(item,done);if(!undo)return;
    edit=null;clearTimeout(undoTimer);clearTimeout(happyTimer);
    joy=done;
    if(joy)happyTimer=setTimeout(()=>{joy=false;drawPup()},1550);
    undoTimer=setTimeout(()=>{undo=null;$('#undo').hidden=true;layout()},6000);
    save();render();
  }
  $('#undo button').onclick=()=>{
    if(!undo)return;
    planner.undo(undo);undo=null;joy=false;clearTimeout(undoTimer);clearTimeout(happyTimer);save();render();
  };
  function row(item) {
    const r=el('div','row'+(item.important?' important':''));
    if(edit && edit.item===item){
      const input=el('input');input.value=edit.value;input.maxLength=500;input.setAttribute('aria-label','Изменить дело');
      input.oninput=()=>{edit.value=input.value};
      const submit=()=>{
        if(!input.value.trim()){input.focus();return}
        item.text=input.value.trim();edit=null;save();render();
      };
      input.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing){e.preventDefault();submit()}};
      r.append(button('Удалить дело',()=>remove(item,false),icon('bin')),input,
        button('Сохранить',submit,icon('ok')),button('Отменить правку',()=>{edit=null;render()},icon('close')));
      requestAnimationFrame(()=>{if(input.isConnected){input.focus();input.select()}});
      return r;
    }
    const label=button('Изменить дело',()=>{edit={item,value:item.text};render()},item.text,'label');
    if(item.day<today)label.append(el('small','', 'С '+short(item.day)+(item.day.slice(0,4)!==today.slice(0,4)?' '+item.day.slice(0,4):'')));
    const star=button(item.important?'Снять приоритет':'Важное дело',()=>{
      item.important=!item.important;save();render();if(item.important)$('#scroll').scrollTop=0;
    },icon('star',undefined,!item.important));
    star.setAttribute('aria-pressed',String(item.important));
    r.append(button('Выполнить — '+item.text,()=>remove(item,true),el('i','tick')),label,star);
    return r;
  }
  function summary(){
    const w=planner.week(),start=w.start.slice(0,7)===w.end.slice(0,7)?Number(w.start.slice(-2)):short(w.start);
    const card=el('section');card.id='summary';
    const title=el('div'),counts=el('div');
    title.append(icon('trophy'),el('strong','', 'Сводка за '+start+'–'+short(w.end)),
      button('Закрыть сводку',()=>{planner.dismissWeek();report=false;save();render()},icon('close',undefined,false,1)));
    counts.append(el('span','', 'Выполнено  '+w.done),el('span','', 'Осталось  '+w.open));
    card.append(title,counts);return card;
  }
  function tasks(){
    const now=selected===today,n=planner.due(today),done=planner.done(today);
    $('#progress').hidden=!now||!(n+done);$('#future').hidden=now;$('#future b').textContent=full(selected);
    $('#progress b').textContent=done+' / '+(done+n);
    $('#fill').style.width=(done/(n+done||1)*100)+'%';
    field.placeholder=now?'Новое дело…':'Добавить на '+short(selected)+'…';
    const rows=planner.items.filter(i=>now?i.day<=today:i.day===selected)
      .sort((a,b)=>Number(b.important)-Number(a.important)||a.day.localeCompare(b.day)).map(row);
    if(now&&(report||planner.showWeek()))rows.unshift(summary());
    replaceContents(list,...rows);
    $('#undo').hidden=!undo;$('#undo span').textContent=undo && undo.done?'Дело выполнено!':'Дело удалено';
  }
  function calendar(){
    const wrap=$('#page'), nav=el('div','nav'),grid=el('div','grid'),buttons=el('div','pair');
    const shift=n=>{month.setMonth(month.getMonth()+n);render()};
    const prev=button('Предыдущий месяц',()=>shift(-1),'‹'),next=button('Следующий месяц',()=>shift(1),'›');
    prev.disabled=iso(month).slice(0,7)<=today.slice(0,7);
    next.disabled=month.getFullYear()===9999&&month.getMonth()===11;
    nav.append(prev,el('b','',caps(month.toLocaleDateString('ru-RU',{month:'long'}))+' '+month.getFullYear()),next);
    for(const name of ['Пн','Вт','Ср','Чт','Пт','Сб','Вс'])grid.append(el('small','',name));
    for(let i=0;i<(month.getDay()+6)%7;i++)grid.append(el('span'));
    const marks=new Set(planner.items.map(i=>i.day));
    for(const d=new Date(month);d.getMonth()===month.getMonth();d.setDate(d.getDate()+1)){
      const day=iso(d),btn=button(full(day),()=>showDay(day),String(d.getDate()));
      btn.disabled=day<today;btn.classList.toggle('flag',marks.has(day));
      btn.classList.toggle('today',day===today);btn.classList.toggle('chosen',day===selected);
      grid.append(btn);
    }
    buttons.append(button('Сегодня',()=>showDay(today)),button('Закрыть',()=>open('')));
    replaceContents(wrap,nav,grid,buttons);
  }
  function menu(){
    const wrap=$('#page');replaceContents(wrap);
    function entry(id,text,action){
      const b=button(text,action,icon(id),'menu-item');b.append(text);wrap.append(b);
    }
    entry('calendar','Календарь',()=>open('calendar'));
    entry('trophy','Сводка за неделю',()=>{report=true;showDay(today)});
    if(manual)entry('resize','Высота по списку дел',()=>{post('reset',{width:false});open('')});
    if(host)entry('resize','Исходный размер окна',()=>{post('reset',{width:true});open('')});
    if(host)entry(startup?'ok':'plus',systemLogin?'Как настроить автозапуск':startup?'Отключить автозапуск':'Включить автозапуск',
      ()=>post('startup',{enabled:!startup}));
    entry('minus','Свернуть в плашку',fold);
    if(host)entry('close','Выйти из виджета',()=>post('quit'));
  }
  function render(){
    $('#frame').classList.toggle('compact',folded);$('#frame').classList.toggle('temporary',!!page);
    $('#unfold').hidden=!folded;$('main').hidden=folded||!!page;$('#page').hidden=folded||!page;
    const count=planner.due(today);
    $('#unfold span').textContent=count?noun(count):'Всё готово';
    $('#date').textContent=full(today);
    icon(page?'close':'menu',$('#menu canvas'));$('#menu').title=page?'Закрыть':'Меню';
    drawPup();
    if(!folded){if(page==='menu')menu();else if(page==='calendar')calendar();else tasks()}
    layout();
  }
  function fold(){folded=true;page='';render()}
  function open(name){
    page=name;folded=false;
    if(name==='calendar'){month=local(selected);month.setDate(1)}
    render();
  }
  function tick(){
    if(!planner)return;
    const now=new Date(),date=iso(now);drawClock(now);
    if(today===date)return;
    if(selected<=date||selected===today)selected=date;
    today=date;planner.tick(today);report=false;
    if(planner.showWeek()&&now.getDay()===5&&!field.value&&!edit&&!page){selected=today;folded=false}
    save();render();
  }
  $('#unfold').onclick=()=>open('');
  $('#menu').onclick=()=>open(page?'':'menu');$('#calendar').onclick=()=>open('calendar');
  $('#fold').onclick=fold;$('#future button').onclick=()=>showDay(today);
  $('#form').onsubmit=e=>{
    e.preventDefault();tick();
    if(field.value.trim()){
      const item=planner.add(field.value,selected);field.value='';save();render();
      const last=Array.from(list.querySelectorAll('.label')).find(b=>b.textContent===item.text);
      if(last)last.scrollIntoView({block:'nearest'});
    }
    field.focus();
  };
  document.addEventListener('keydown',e=>{
    if(e.isComposing)return;
    if(e.key==='Escape'){
      if(page||folded)open('');
      else if(edit){edit=null;render()}
      else if(selected!==today)showDay(today);else fold();
    }
    if(!e.metaKey)return;
    if(e.key==='n'){e.preventDefault();open('');field.focus()}
    if(e.key==='d'){e.preventDefault();open(page==='calendar'?'':'calendar')}
  });
  window.pixelPrefs=p=>{
    startup=!!p.startup;manual=!!p.manual;systemLogin=!!p.systemLogin;
    if(page==='menu')render();
  };
  window.pixelExpand=()=>open('');
  window.pixelInit=({state,startup:s,manual:m,folded:f,systemLogin:login})=>{
    systemLogin=!!login;
    const now=new Date();today=selected=iso(now);drawClock(now);
    planner=new Planner(state,today);startup=s;manual=m;folded=!!f&&!planner.showWeek();
    render();save();
  };
  if(window.ResizeObserver)new ResizeObserver(()=>{if(planner)layout()}).observe(list);
  let width=innerWidth;
  window.addEventListener('resize',()=>{if(width!==innerWidth&&planner){width=innerWidth;layout()}});
  setInterval(tick,5000);window.addEventListener('focus',tick);
  setInterval(()=>{if(planner&&!joy){drawPup(true);setTimeout(()=>drawPup(),150)}},5100);
  if(host)post('ready');
  else{
    let state=null;try{state=JSON.parse(localStorage.getItem('pixelday.preview'))}catch{}
    window.pixelInit({state,startup:false,manual:false,folded:false});
  }
})();
