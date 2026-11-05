// Exercise the unmodified bridge with a deterministic, interruptible game loop.
const vm = require('node:vm');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const source = fs.readFileSync('harness/bridge.js', 'utf8');
function rig() {
  let packets=[], requests=[], timers=[], frames=0, moving=0, blocked=false, stepBlock=false, onUpdate=()=>{};
  function Scene_Map() {} function Scene_Battle() {} function Scene_Name() {}
  function Window_SavefileList() {} function Window_MenuStatus() {} function Window_BattleStatus() {}
  function Game_Message() {} Game_Message.prototype.add=function(){};
  function Game_Player() {} Game_Player.prototype.getInputDirection=function(){return 0};
  Game_Player.prototype.executeMove=function(d){this.d=d;this.x+=d===6?1:d===4?-1:0;this.y+=d===2?1:d===8?-1:0;moving=2};
  function Window_BattleLog() {} Window_BattleLog.prototype.addText=function(){};
  function Sprite_Animation() {} Sprite_Animation.prototype.isPlaying=function(){return this.playing};
  Sprite_Animation.prototype.update=function(){this.playing=false};
  const player={x:0,y:0,d:2,direction(){return this.d},canMove(){return !blocked&&!moving&&!stepBlock},isMoving(){return moving>0},
    isTransferring(){return false},canPass(){return true},isMovementSucceeded(){return true}};
  Object.setPrototypeOf(player,Game_Player.prototype);
  const message={busy:false,text:'',choice:false,isBusy(){return this.busy},allText(){return this.text},choices(){return this.choice?['Yes','No']:[]},isChoice(){return this.choice},isNumberInput(){return false},isItemChoice(){return false}};
  const ctx={console,Date,Math,JSON,String,Object,Error,FUNGER_CONFIG:{url:'http://local',token:'test',pauseBetweenActions:true},setTimeout(f){timers.push(f)},
    XMLHttpRequest:function(){requests.push(this);this.open=()=>{};this.setRequestHeader=()=>{};this.send=s=>packets.push(JSON.parse(s))},
    Scene_Map,Scene_Battle,Scene_Name,Game_Message,Game_Player,Window_BattleLog,Sprite_Animation,Window_SavefileList,Window_MenuStatus,Window_BattleStatus,
    SceneManager:{_scene:new Scene_Map(),_sceneStarted:true,_nextScene:null,isSceneChanging(){return !!this._nextScene},updateScene(){frames++;stepBlock=false;if(!moving&&player.canMove()){const d=player.getInputDirection();if(d)player.executeMove(d)}if(moving){moving--;if(!moving)stepBlock=true}onUpdate()}},
    Input:{update(){},isPressed(){return false},isTriggered(){return false},isRepeated(){return false}},
    BattleManager:{_phase:'input',processEscape(){},actor(){return null}},
    $gameMessage:message,$gameParty:{members(){return []},allItems(){return []},battleMembers(){return []}},
    $gameMap:{mapId(){return 1},events(){return []},roundX(x){return x},roundY(y){return y},isValid(){return true},displayName(){return 'Test'},isEventRunning(){return blocked}},
    $gamePlayer:player,$dataMap:{},$gameTemp:{clearDestination(){}},$gameTroop:{aliveMembers(){return []}},Graphics:{width:816,height:624},DataManager:{}};
  ctx.window=ctx;vm.createContext(ctx);vm.runInContext(source,ctx);ctx.onload();
  const state=()=>packets.at(-1).state;
  function response(command){let x=requests.at(-1);x.status=200;x.responseText=JSON.stringify({command});x.onload()}
  function publish(){assert(timers.length);timers.shift()();return packets.at(-1)}
  function poll(){response(null);return publish()}
  function send(a){response({id:'cmd',action:{context:state().context,...a},deadline:Date.now()+10000})}
  function tick(n=1){for(let i=0;i<n;i++)ctx.SceneManager.updateScene()}
  return {ctx,player,message,state,poll,send,tick,publish,get frames(){return frames},set blocked(v){blocked=v},set update(f){onUpdate=f}};
}
function menu(list, handler=()=>{}) {
  return {active:true,visible:true,openness:255,_index:0,_list:list,maxItems(){return this._list.length},index(){return this._index},select(i){this._index=i},
    isCurrentItemEnabled(){return this._list[this._index]?.enabled!==false},isOkEnabled(){return true},processOk(){handler(this._index)}};
}
let tests=0;
function test(name,fn){fn();tests++;console.log('ok',name)}
test('assisted timing freezes idle simulation and bounded wait advances exact frames',()=>{
  const r=rig();r.tick(20);assert.equal(r.frames,0);assert(r.state().timing.paused);
  r.send({type:'wait',frames:5});r.tick(15);assert.equal(r.frames,5);assert.equal(r.publish().completed.reason,'wait_complete');
});
test('assisted timing lets opening windows finish before pausing',()=>{
  const r=rig();const title={constructor:{name:'Scene_Title'},_commandWindow:menu([{name:'Continue'}])};
  title._commandWindow.openness=32;r.ctx.SceneManager._scene=title;
  r.update=()=>title._commandWindow.openness=Math.min(255,title._commandWindow.openness+32);
  r.poll();assert.equal(r.state().timing.paused,false);r.tick(20);assert.equal(title._commandWindow.openness,255);assert.equal(r.frames,7);assert(r.poll().state.timing.paused);
});
test('movement completes multiple tiles despite transient canMove=false',()=>{
  const r=rig();r.send({type:'move',direction:6,tiles:4});r.tick(30);
  const p=r.publish();assert.equal(r.player.x,4);assert.equal(p.completed.moved,4);assert.equal(p.completed.reason,'destination_reached');assert(p.state.timing.paused);
});
test('movement stops on a real event without another step',()=>{
  const r=rig();r.send({type:'move',direction:6,tiles:10});r.tick();r.blocked=true;r.tick();
  assert.equal(r.publish().completed.reason,'event_or_dialogue');assert.equal(r.player.x,1);
});
test('scene race cannot turn interact into a battle attack',()=>{
  const r=rig();let attacks=0;r.send({type:'interact'});r.tick();
  r.update=()=>{r.ctx.SceneManager._scene=new r.ctx.Scene_Battle();if(r.ctx.Input.isTriggered('ok'))attacks++};
  r.tick();const p=r.publish();assert.equal(attacks,0);assert.equal(p.completed.ok,false);assert.equal(p.completed.input_consumed,false);
});
test('same-scene dialogue change also rejects a queued key',()=>{
  const r=rig();let selected=0;r.send({type:'interact'});r.tick();
  r.update=()=>{r.message.busy=true;r.message.choice=true;if(r.ctx.Input.isTriggered('ok'))selected++};
  r.tick();assert.equal(r.publish().completed.ok,false);assert.equal(selected,0);
});
test('stale and missing context fail before sending input',()=>{
  const r=rig();r.send({type:'interact',context:'old-session:1'});r.tick();assert.equal(r.publish().completed.ok,false);
  r.send({type:'interact',context:null});r.tick();assert.equal(r.publish().completed.ok,false);
});
test('strict revision accepts unchanged state before action timing changes',()=>{
  const r=rig();r.send({type:'wait',frames:1,expected_revision:r.state().revision});r.tick(5);assert.equal(r.publish().completed.ok,true);
});
test('menu action uses menu alias and releases pulse',()=>{
  const r=rig();let opens=0;r.update=()=>{if(r.ctx.Input.isTriggered('menu'))opens++};
  r.send({type:'menu'});r.tick(10);assert.equal(r.publish().completed.ok,true);assert.equal(opens,1);assert.equal(r.ctx.Input.isTriggered('menu'),false);
});
test('cancel in overworld opens menu rather than silently doing nothing',()=>{
  const r=rig();let opens=0;r.update=()=>{if(r.ctx.Input.isTriggered('menu'))opens++};
  r.send({type:'press',key:'cancel'});r.tick(10);assert.equal(r.publish().completed.ok,true);assert.equal(opens,1);
});
test('choose by label respects disabled and ambiguous entries',()=>{
  const r=rig();let chosen=0;r.ctx.SceneManager._scene._commandWindow=menu([{name:'Allowed',enabled:true},{name:'Disabled',enabled:false}],()=>chosen++);r.poll();
  r.send({type:'choose',option:'Disabled'});r.tick();assert.equal(r.publish().completed.ok,false);assert.equal(chosen,0);
  r.send({type:'choose',option:'Allowed'});r.tick(5);assert.equal(r.publish().completed.ok,true);assert.equal(chosen,1);
});
test('advance never confirms dialogue choices',()=>{
  const r=rig();r.message.busy=true;r.message.choice=true;r.ctx.SceneManager._scene._messageWindow={pause:true};r.poll();
  r.send({type:'advance'});r.tick();assert.equal(r.publish().completed.reason,'choice_required');assert.equal(r.ctx.Input.isTriggered('ok'),false);
});
test('name input confirms through editor and rejects overlong names',()=>{
  const r=rig();const naming=new r.ctx.Scene_Name();let name='Old',confirmed='';
  naming._editWindow={_maxLength:8,name(){return name},back(){if(!name)return false;name=name.slice(0,-1);return true},add(c){name+=c}};
  naming._inputWindow=menu([{name:'OK'}]);naming.onInputOk=()=>confirmed=name;r.ctx.SceneManager._scene=naming;r.poll();
  r.send({type:'name',text:'Claude'});r.tick(5);assert.equal(r.publish().completed.ok,true);assert.equal(confirmed,'Claude');
  r.send({type:'name',text:'TooLongName'});r.tick();assert.equal(r.publish().completed.ok,false);assert.equal(name,'Claude');
});
test('coin faces are recorded only when an animation ends',()=>{
  const r=rig();const coin=new r.ctx.Sprite_Animation();coin.playing=true;coin._animation={name:'Coin Flip_Heads_Tails'};
  assert.equal(r.state().history.length,0);coin.update();assert.equal(r.poll().state.history.at(-1).text,'Revealed: Heads / Tails');
});
test('game screenshot renders without advancing simulation',()=>{
  const r=rig();let renders=0;r.ctx.Graphics._renderer={render(){renders++}};r.ctx.Graphics._canvas={toDataURL(){return 'data:image/png;base64,dGVzdA=='}};
  r.send({type:'screenshot'});r.tick(10);const p=r.publish();assert.equal(r.frames,0);assert.equal(renders,1);assert.equal(p.completed.image,'dGVzdA==');
});
test('realtime configuration unfreezes simulation and can be reversed',()=>{
  const r=rig();r.send({type:'configure',pause_between_actions:false});r.tick(10);assert.equal(r.frames,10);assert.equal(r.publish().state.timing.mode,'realtime');
  r.send({type:'configure',pause_between_actions:true});r.tick(10);assert.equal(r.frames,10);assert(r.publish().state.timing.paused);
});
test('Run macro goes through skill category, Run, and actor confirmation',()=>{
  const r=rig();const battle=new r.ctx.Scene_Battle();let runs=0,escapes=0;
  const skill={id:40,name:'Run',stypeId:1};
  const actor={skills(){return [skill]},canUse(){return true},name(){return 'Claude'}};
  r.ctx.BattleManager.actor=()=>actor;r.ctx.BattleManager.processEscape=()=>escapes++;
  r.ctx.$gameParty.battleMembers=()=>[actor];
  battle._actorCommandWindow=menu([{name:'Skills',symbol:'skill',ext:1}],()=>{battle._actorCommandWindow.active=false;battle._skillWindow.active=true});
  battle._skillWindow=menu([{name:'Run'}],()=>{battle._skillWindow.active=false;battle._actorWindow.active=true});battle._skillWindow._data=[skill];battle._skillWindow.active=false;
  battle._actorWindow=menu([{name:'Claude'}],()=>{runs++;battle._actorWindow.active=false;battle._actorCommandWindow.active=true});battle._actorWindow.active=false;
  r.ctx.SceneManager._scene=battle;r.poll();r.send({type:'flee'});r.tick(10);
  assert.equal(r.publish().completed.ok,true);assert.equal(runs,1);assert.equal(escapes,0);
});
console.log(`${tests} bridge tests passed`);
