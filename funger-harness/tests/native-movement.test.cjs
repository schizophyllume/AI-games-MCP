// Uses the installed RPG Maker engine and actual guard page data; no save files.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const root='Fear & Hunger/www/js/';
function rig(bridged=true){
 let request,packet,timer,frames=0;
 const c={console,Utils:{isOptionValid(){return false}},Input:{dir4:0,isPressed(){return false},isTriggered(){return false},isRepeated(){return false}},TouchInput:{isTriggered(){return false}},ConfigManager:{alwaysDash:false},Graphics:{width:816,height:624},AudioManager:{playSe(){}},ImageManager:{isObjectCharacter(){return false}},DataManager:{},SceneManager:{_sceneStarted:true,isSceneChanging(){return false}},FUNGER_CONFIG:{url:'local',token:'test'},setTimeout(f){timer=f},XMLHttpRequest:function(){request=this;this.open=()=>{};this.setRequestHeader=()=>{};this.send=s=>packet=JSON.parse(s)}};
 c.window=c;vm.createContext(c);
 vm.runInContext('Array.prototype.contains=function(v){return this.indexOf(v)>=0}; Number.prototype.mod=function(n){return ((this%n)+n)%n}; Math.randomInt=function(n){return 0}',c);
 vm.runInContext(fs.readFileSync(root+'rpg_objects.js','utf8'),c);
 vm.runInContext(fs.readFileSync(root+'plugins.js','utf8'),c);
 c.PluginManager={parameters(name){return c.$plugins.find(p=>p.name===name).parameters}};
 for(const name of ['YEP_EventChasePlayer','YEP_StopMapMovement'])vm.runInContext(fs.readFileSync(root+'plugins/'+name+'.js','utf8'),c);
 vm.runInContext(`
 function Scene_Map(){};function Window_MenuStatus(){};function Window_BattleStatus(){};function Window_SavefileList(){};
 function Window_BattleLog(){};Window_BattleLog.prototype.addText=function(){};
 function Sprite_Animation(){};Sprite_Animation.prototype.update=function(){};
 BattleManager={processEscape:function(){}};
 $dataSystem={optTransparent:false,optFollowers:false};
 $gameParty={maxBattleMembers:function(){return 1},battleMembers:function(){return []},members:function(){return []},allItems:function(){return []},leader:function(){return null},increaseSteps:function(){},onPlayerWalk:function(){},hasEncounterNone:function(){return true}};
 $gameTemp=new Game_Temp();$gameMessage=new Game_Message();
 Game_Map.prototype.createVehicles=function(){this._vehicles=[]};
 $gameMap=new Game_Map();$gameMap._mapId=1;
 $gameMap.isPassable=function(x,y,d){return x!==10 && !(x===9&&d===6)};
 $gameMap.isLadder=$gameMap.isBush=$gameMap.isDamageFloor=function(){return false};
 $gameMap.boat=$gameMap.ship=function(){return {posNt:function(){return false}}};
 $gameMap.setupStartingEvent=function(){return false};
 $gamePlayer=new Game_Player();
 $gameMap.updateScroll=function(){};
 SceneManager._scene=new Scene_Map();
 SceneManager.updateScene=function(){ $gameMap.events().forEach(function(e){e.update()});$gamePlayer.update(true); };
 `,c);
 c.$dataMap={width:30,height:20,scrollType:0,displayName:'Fixture',events:[],encounterStep:30};
 const originalUpdate=c.SceneManager.updateScene;c.SceneManager.updateScene=function(){frames++;originalUpdate()};
 c.$gamePlayer.setPosition(2,5);
 if(bridged){vm.runInContext(fs.readFileSync('harness/bridge.js','utf8'),c);c.onload()}
 function poll(extra={}){request.status=200;request.responseText=JSON.stringify(extra);request.onload();timer();return packet}
 function move(tiles=10){poll({command:{id:'move',deadline:Date.now()+20000,action:{type:'move',direction:6,tiles,context:packet.state.context}}})}
 function tick(n){for(let i=0;i<n;i++)c.SceneManager.updateScene()}
 function guard(x=4){
   const page=JSON.parse(fs.readFileSync('Fear & Hunger/www/data/Map001.json')).events[9].pages[0];
   c.$dataMap.events[9]={id:9,x,y:5,pages:[page]};
   // Select the live guard page without executing story switches or battle commands.
   const e=Object.create(c.Game_Event.prototype);c.Game_Character.prototype.initialize.call(e);e._mapId=1;e._eventId=9;e._pageIndex=0;e.setPosition(x,5);e.setupPageSettings();e.clearChaseSettings();
   c.$gameMap._events[9]=e;return e;
 }
 return {c,move,tick,poll,guard,get frames(){return frames}};
}
let tests=0;function test(name,fn){fn();tests++;console.log('ok',name)}
test('native input completes exactly four tiles',()=>{const r=rig();r.move(4);r.tick(100);const p=r.poll();assert.equal(r.c.$gamePlayer.x,6);assert.equal(p.completed.moved,4);assert.equal(p.completed.reason,'destination_reached')});
test('solid live entrance guard blocks batch and receives player contact',()=>{const r=rig();const guard=r.guard();guard._moveType=0;r.poll();r.move();r.tick(100);assert.equal(r.c.$gamePlayer.x,3);assert(guard.isStarting());assert.equal(r.poll().completed.reason,'event_or_dialogue');assert.equal(r.c.$gamePlayer.isThrough(),false)});
test('native wall collision ends batch',()=>{const r=rig();r.move(20);r.tick(180);assert.equal(r.c.$gamePlayer.x,9);assert.equal(r.poll().completed.reason,'blocked')});
test('realtime idle guard pursues and triggers contact',()=>{const r=rig();const guard=r.guard(6);guard.setDirection(4);guard._chaseRange=5;guard._seePlayer=true;guard._stopCount=1;r.tick(120);assert(r.frames===120);assert(guard.x<6);assert(guard.isStarting());assert.equal(r.c.$gamePlayer.x,2);assert.equal(r.poll().state.timing.mode,'realtime')});
test('bridge and keyboard have matching movement and pursuit per frame',()=>{const a=rig(),b=rig(false);for(const r of [a,b]){const g=r.guard(7);g.setDirection(4);g._chaseRange=5;g._seePlayer=true;g._stopCount=1}a.poll();a.move(20);b.c.Input.dir4=6;for(let i=0;i<60;i++){a.tick(1);b.tick(1);assert.equal(a.c.$gamePlayer.x,b.c.$gamePlayer.x);assert.equal(a.c.$gamePlayer._realX,b.c.$gamePlayer._realX);assert.equal(a.c.$gameMap.event(9).x,b.c.$gameMap.event(9).x)}});
test('coaching interrupt stops a batch and freezes until acknowledgement',()=>{const r=rig();r.move(20);r.tick(4);const p=r.poll({hold:true});const x=r.c.$gamePlayer.x;const frames=r.frames;r.tick(100);assert.equal(r.frames,frames);assert.equal(r.c.$gamePlayer.x,x);r.poll({hold:true});assert.equal(p.completed.reason,'interrupted_by_user');r.poll({hold:false});r.tick(30);assert(r.frames>frames);assert.equal(r.c.$gamePlayer.x,x)});
test('interrupt cancels an action even if acknowledged before game polls',()=>{const r=rig();r.move(20);r.tick(3);const x=r.c.$gamePlayer.x;const p=r.poll({hold:false,cancel_id:'move'});assert.equal(p.completed.reason,'interrupted_by_user');r.tick(50);assert.equal(r.c.$gamePlayer.x,x)});
test('queued action is rejected before execution when coaching hold arrives',()=>{const r=rig();const p=r.poll({hold:true,command:{id:'queued',deadline:Date.now()+20000,action:{type:'move',direction:6,tiles:10,context:'unused'}}});r.tick(30);assert.equal(r.c.$gamePlayer.x,2);assert.equal(p.completed.reason,'interrupted_by_user')});
console.log(tests+' native movement tests passed');
