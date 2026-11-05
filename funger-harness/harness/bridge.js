/* Fear & Hunger companion. ES5 for the game's bundled NW.js runtime. */
(function () {
    'use strict';
    var config = window.FUNGER_CONFIG;
    if (!config) return;
    var session = Date.now() + '-' + Math.random().toString(36).slice(2);
    var active = null, completed = null, incoming = null, history = [], sequence = 0;
    var revision = 0, signature = '', pulse = null, controlRevision = 0, controlSignature = '', controlScene = null;
    var pauseBetweenActions = config.pauseBetweenActions === true, badge = null, steeringHold = false;
    function log(kind, text) {
        history.push({id: ++sequence, kind: kind, text: String(text)});
        if (history.length > 30) history.shift();
    }
    function scene() { return SceneManager._scene; }
    function sceneName() { return scene() ? scene().constructor.name : 'boot'; }
    function mode() {
        if (sceneName() === 'Scene_Name') return 'name_entry';
        if (sceneName() === 'Scene_Gameover') return 'game_over';
        if (sceneName() === 'Scene_Title') return 'title';
        if (window.$gameMessage && $gameMessage.isBusy()) return 'dialogue';
        if (sceneName() === 'Scene_Battle') return 'combat';
        if (sceneName() === 'Scene_Map') return 'overworld';
        return 'menu';
    }
    function windows() {
        var s = scene(), result = [];
        if (!s) return result;
        Object.keys(s).forEach(function (key) {
            var w = s[key];
            if (w && w.active && w.visible && w.openness === 255 && typeof w.maxItems === 'function') {
                result.push({id: key, window: w});
            }
        });
        return result;
    }
    function choices(w) {
        var result = [], n = Math.min(w.maxItems(), 300);
        for (var i = 0; i < n; i++) {
            var command = w._list && w._list[i];
            var item = (w._data && w._data[i]) || (w._enemies && w._enemies[i]);
            if (!item && (w instanceof Window_MenuStatus || w instanceof Window_BattleStatus)) item = $gameParty.members()[i];
            var name = command ? command.name : item ? (typeof item.name === 'function' ? item.name() : item.name) : null;
            if (w === scene()._choiceWindow || (scene()._messageWindow && w === scene()._messageWindow._choiceWindow)) name = $gameMessage.choices()[i];
            if (w instanceof Window_SavefileList) name = 'Save ' + (i + 1);
            var enabled = command ? command.enabled !== false : item && typeof w.isEnabled === 'function' ? !!w.isEnabled(item) : true;
            if (w instanceof Window_SavefileList && w._mode === 'load') enabled = DataManager.isThisGameFile(i + 1);
            result.push({index: i, label: name || 'Entry ' + i, enabled: enabled, symbol: command ? command.symbol : undefined});
        }
        return result;
    }
    // Choice windows belong to the message window, not directly to the scene.
    var baseWindows = windows;
    windows = function () {
        var result = baseWindows(), mw = scene() && scene()._messageWindow;
        if (mw) ['_choiceWindow', '_numberWindow', '_itemWindow'].forEach(function (key) {
            var w = mw[key];
            if (w && w.active && w.visible && w.openness === 255 && typeof w.maxItems === 'function') result.push({id: '_messageWindow.' + key, window: w});
        });
        return result;
    };
    function ready() {
        return !!SceneManager._sceneStarted && !SceneManager.isSceneChanging() && !SceneManager._stopped &&
            !(scene() && scene().isBusy && scene().isBusy());
    }
    function controlContext() {
        var value = [sceneName(), mode(), windows().map(function (e) { return [e.id, e.window.index(), choices(e.window)]; })];
        if (sceneName() === 'Scene_Map' && window.$gamePlayer && window.$gameMap) value.push([$gameMap.mapId(), $gamePlayer.x, $gamePlayer.y, $gamePlayer.direction()]);
        if (window.$gameMessage) value.push([$gameMessage.allText(), $gameMessage.choices()]);
        var encoded = JSON.stringify(value);
        if (controlScene !== scene() || encoded !== controlSignature) {
            controlRevision++; controlSignature = encoded; controlScene = scene();
        }
        return session + ':' + controlRevision;
    }
    function decisionPoint() {
        if (!ready()) return false;
        if (mode() === 'dialogue') return windows().length > 0 || !!(scene()._messageWindow && scene()._messageWindow.pause);
        if (sceneName() === 'Scene_Map') return !$gamePlayer.isMoving() && !$gamePlayer.isTransferring() && !$gameMap.isEventRunning() && $gamePlayer.canMove();
        return windows().length > 0 || mode() === 'game_over';
    }
    function frozen() { return steeringHold || pauseBetweenActions && !active && !incoming && !pulse && decisionPoint(); }
    function setPulse(key, strict) {
        pulse = {key: key, scene: scene(), mode: mode(), context: strict === false ? null : controlContext(), consumed: false};
    }
    function validPulse() {
        return pulse && pulse.scene === scene() && pulse.mode === mode() && !SceneManager.isSceneChanging() &&
            (!pulse.context || pulse.context === controlContext());
    }
    function observe() {
        var s = scene(), state = {session: session, mode: mode(), scene: sceneName(), ready: ready(), decision_ready: decisionPoint(), context: controlContext(), timing: {mode: pauseBetweenActions ? 'assisted' : 'realtime', paused: frozen(), coaching_hold: steeringHold, note: 'Assisted mode pauses simulation at decisions; F9 toggles realtime.'}, windows: [], history: history.slice()};
        if (s && s._helpWindow && s._helpWindow.visible) state.help = s._helpWindow._text || '';
        state.windows = windows().map(function (entry) { return {id: entry.id, selected: entry.window.index(), options: choices(entry.window)}; });
        if (window.$gameParty) {
            state.party = $gameParty.members().map(function (a) { return {id: a.actorId(), name: a.name(), body: a.hp, max_body: a.mhp, mind: a.mp, max_mind: a.mmp, states: a.states().map(function (x) { return {id: x.id, name: x.name}; })}; });
            state.inventory = $gameParty.allItems().map(function (x) { return {id: x.id, kind: DataManager.isItem(x) ? 'item' : DataManager.isWeapon(x) ? 'weapon' : 'armor', name: x.name, count: $gameParty.numItems(x), description: x.description}; });
        }
        if (window.$gameMessage) state.dialogue = {text: $gameMessage.allText(), choices: $gameMessage.choices().slice(), waiting_for_advance: !!(s && s._messageWindow && s._messageWindow.pause)};
        if (s && s._editWindow && mode() === 'name_entry') state.name_entry = {text: s._editWindow.name(), max_length: s._editWindow._maxLength};
        if (window.$gameMap && window.$gamePlayer && $gameMap.mapId() && window.$dataMap && sceneName() === 'Scene_Map') {
            var p = $gamePlayer, events = [];
            $gameMap.events().forEach(function (e) {
                // Screen bounds and opacity are useful filters, but do not prove line of sight.
                if (e._erased || !e.page() || e.isTransparent() || e.opacity() === 0 || (!e.characterName() && !e.tileId())) return;
                if (e.screenX() < 0 || e.screenX() > Graphics.width || e.screenY() < 0 || e.screenY() > Graphics.height) return;
                events.push({id: e.eventId(), x: e.x, y: e.y, graphic: e.characterName(), solid: !e.isThrough() && e.isNormalPriority(), moving: e.isMoving(), distance: $gameMap.distance(p.x, p.y, e.x, e.y), identification: 'unidentified; consult screenshot', save_opportunity: e.list().some(function (c) { return c.code === 102 && c.parameters[0].some(function (label) { return /save.*rest|rest.*save/i.test(label); }); }) ? 'Save & Rest interaction on active event page; may be conditional or dangerous.' : undefined});
            });
            var grid = [];
            for (var dy = -3; dy <= 3; dy++) {
                var row = [];
                for (var dx = -3; dx <= 3; dx++) {
                    var x = $gameMap.roundX(p.x + dx), y = $gameMap.roundY(p.y + dy);
                    row.push({x: x, y: y, exits: $gameMap.isValid(x, y) ? [2, 4, 6, 8].filter(function (d) { return p.canPass(x, y, d); }) : []});
                }
                grid.push(row);
            }
            state.location = {map_id: $gameMap.mapId(), name: $gameMap.displayName() || 'Unnamed room', x: p.x, y: p.y, facing: p.direction(), moving: p.isMoving(), can_move: p.canMove(), event_running: $gameMap.isEventRunning(), through: !!(p.isThrough && p.isThrough()), debug_through: !!(p.isDebugThrough && p.isDebugThrough())};
            state.nearby = events;
            state.local_navigation = {note: 'Engine passability, not visual line of sight. Directions: 2 south, 4 west, 6 east, 8 north.', grid: grid};
        }
        if (mode() === 'combat') {
            state.combat = {phase: BattleManager._phase, actor: BattleManager.actor() ? BattleManager.actor().name() : null,
                targets: $gameTroop.aliveMembers().filter(function (e) { return e.isAppeared(); }).map(function (e) { return {index: e.index(), name: e.name()}; })};
        }
        var encoded = JSON.stringify(state);
        if (encoded !== signature) { revision++; signature = encoded; }
        state.revision = revision;
        return state;
    }
    function finish(reason, error) {
        if (!active) return;
        completed = {id: active.id, ok: !error, reason: reason, moved: active.moved || 0,
            method: active.method, image: active.image, input_consumed: active.inputConsumed || false};
        if (active.action.type !== 'screenshot' && active.action.type !== 'configure') controlRevision++;
        pulse = null;
        active = null;
    }
    function fail(message) { throw new Error(message); }
    function integer(n, min, max) { return typeof n === 'number' && n === Math.floor(n) && n >= min && n <= max; }
    function confirm(w, index) {
        if (!w || !integer(index, 0, w.maxItems() - 1) || !w.active || !w.visible || w.openness !== 255 || typeof w.processOk !== 'function') fail('No such active option.');
        var old = w.index(); w.select(index);
        if (!choices(w)[index].enabled || !w.isCurrentItemEnabled() || (w.isOkEnabled && !w.isOkEnabled())) { w.select(old); fail('Option is disabled.'); }
        w.processOk();
    }
    function start(command) {
        var priorRevision = observe().revision;
        active = command;
        var a = command.action, s = scene();
        if (command.deadline < Date.now()) return finish('expired', true);
        if (a.type === 'screenshot') {
            if (!scene() || !Graphics._renderer || !Graphics._canvas) fail('Game renderer is not ready.');
            Graphics._renderer.render(scene());
            var data = Graphics._canvas.toDataURL('image/png');
            if (data.length > 2500000) fail('Game screenshot exceeds size limit.');
            command.image = data.split(',')[1];
            return finish('screenshot_captured');
        }
        if (steeringHold) return finish('interrupted_by_user', true);
        if (a.type === 'configure') {
            if (typeof a.pause_between_actions !== 'boolean') fail('pause_between_actions must be boolean.');
            pauseBetweenActions = a.pause_between_actions;
            log('harness', pauseBetweenActions ? 'Assisted timing enabled: pauses at decisions.' : 'Realtime timing enabled.');
            return finish('configured');
        }
        if (!a.context || a.context !== controlContext()) return finish('stale_context; observe before acting', true);
        if (a.expected_revision !== undefined && a.expected_revision !== priorRevision) return finish('stale_observation', true);
        if (!ready()) return finish('scene_not_ready', true);
        command.initialScene = s;
        command.initialMode = mode();
        command.initialContext = controlContext();
        command.frames = 0;
        if (a.type === 'move') {
            if (mode() !== 'overworld' || !$gamePlayer.canMove() || $gamePlayer.isMoving()) fail('Movement is unavailable.');
            if (!integer(a.tiles, 1, 50) || [2, 4, 6, 8].indexOf(a.direction) < 0) fail('Use direction 2/4/6/8 and 1–50 tiles.');
            command.mapId = $gameMap.mapId(); command.moved = 0;
        } else if (a.type === 'choose') {
            var candidates = windows().filter(function (e) { return !a.window || e.id === a.window; });
            var entry;
            if (typeof a.option === 'string') {
                var matches = [];
                candidates.forEach(function (e) { choices(e.window).forEach(function (o) {
                    if (o.label.toLowerCase() === a.option.toLowerCase() || o.symbol === a.option) matches.push({entry: e, index: o.index});
                }); });
                if (matches.length !== 1) fail('Option is missing or ambiguous; specify a window and index.');
                entry = matches[0].entry; a.index = matches[0].index;
            } else entry = candidates[0];
            if (!entry) fail('No such active window.');
            // The event reads Shift after the choice window closes, so its modifier
            // is scoped to this scene rather than the now-closed choice window.
            confirm(entry.window, a.index);
            if (a.shift === true) setPulse('shift', false);
            command.settle = 2;
        } else if (a.type === 'name') {
            if (mode() !== 'name_entry' || !s._editWindow || !s._inputWindow.active) fail('No active name editor.');
            if (typeof a.text !== 'string' || !a.text.trim() || a.text.length > s._editWindow._maxLength || /[\x00-\x1f]/.test(a.text)) fail('Name must be nonempty and within the editor limit.');
            while (s._editWindow.back()) {}
            for (var i = 0; i < a.text.length; i++) s._editWindow.add(a.text.charAt(i));
            s.onInputOk(); command.settle = 2;
        } else if (a.type === 'interact' || a.type === 'menu') {
            if (mode() !== 'overworld' || !$gamePlayer.canMove() || $gamePlayer.isMoving()) fail('Overworld control is unavailable.');
            command.key = a.type === 'interact' ? 'ok' : 'menu';
            command.needsPulse = true;
        } else if (a.type === 'press') {
            if (['ok', 'cancel', 'up', 'down', 'left', 'right', 'pageup', 'pagedown', 'shift'].indexOf(a.key) < 0) fail('Unknown key.');
            command.key = a.key === 'cancel' && mode() === 'overworld' ? 'menu' : a.key;
            command.needsPulse = true;
        } else if (a.type === 'advance') {
            if (mode() !== 'dialogue') fail('No dialogue to advance.');
            command.advanced = 0;
        } else if (a.type === 'wait') {
            if (!integer(a.frames, 1, 600)) fail('Use 1–600 simulation frames.');
        } else if (a.type === 'flee') {
            if (mode() !== 'combat') fail('Not in combat.');
            if (a.method !== undefined && ['run', 'escape'].indexOf(a.method) < 0) fail('Flee method must be run or escape.');
            command.method = a.method || 'run'; command.stage = 0;
            command.actor = BattleManager.actor();
        } else fail('Unknown action type.');
    }
    function tick() {
        try {
            if (!active) return;
            var c = active, a = c.action;
            c.frames++;
            if (Date.now() > c.deadline) return finish('timeout; observe before retrying', true);
            if (c.settle !== undefined) {
                if (--c.settle <= 0 && decisionPoint()) finish('action_complete');
                return;
            }
            if (c.needsPulse) {
                if (controlContext() !== c.initialContext || !ready()) return finish('context_changed_before_input', true);
                setPulse(c.key); c.needsPulse = false; c.awaitPulse = true;
                return;
            }
            if (c.awaitPulse) {
                c.awaitPulse = false;
                if (!c.inputConsumed) return finish('input_not_consumed; inspect state', true);
                c.settle = 1;
                return;
            }
            if (a.type === 'move') {
                if (c.stepPending && !$gamePlayer.isMoving()) { c.moved++; c.stepPending = false; }
                if (SceneManager.isSceneChanging() || scene() !== c.initialScene || $gameMap.mapId() !== c.mapId || $gamePlayer.isTransferring()) return finish('scene_or_map_changed');
                if (mode() !== 'overworld' || $gameMap.isEventRunning()) return finish('event_or_dialogue');
                // canMove can be false during normal movement. Finish the step first.
                if ($gamePlayer.isMoving()) return;
                if (!$gamePlayer.canMove()) {
                    c.blockedFrames = (c.blockedFrames || 0) + 1;
                    if (c.blockedFrames >= 30) finish('player_control_unavailable');
                    return;
                }
                c.blockedFrames = 0;
                if (c.moved >= a.tiles) return finish('destination_reached');
                // Direction is consumed by native moveByInput during the next player update.
                if (c.attemptedStep) { c.attemptedStep = false; return finish('blocked'); }
            } else if (a.type === 'advance') {
                if (scene() !== c.initialScene || mode() !== 'dialogue') return finish('dialogue_finished');
                if ($gameMessage.isChoice() || $gameMessage.isNumberInput() || $gameMessage.isItemChoice()) return finish('choice_required');
                var mw = scene()._messageWindow;
                if (c.cooldown) { c.cooldown--; return; }
                if (c.advanced >= 20) return finish('page_limit');
                if (mw && mw.pause) { setPulse('ok'); c.cooldown = 2; c.advanced++; }
            } else if (a.type === 'wait') {
                if (scene() !== c.initialScene || mode() !== c.initialMode || (decisionPoint() && controlContext() !== c.initialContext)) return finish('new_decision');
                if (c.frames >= a.frames) finish('wait_complete');
            } else if (a.type === 'flee') {
                if (scene() !== c.initialScene || mode() !== 'combat') return finish('combat_context_changed', true);
                var ws = windows(), found = null;
                if (c.method === 'run') {
                    if (c.stage === 0) {
                        var ac = scene()._actorCommandWindow;
                        if (!ac || !ac.active || !c.actor) return finish('select_actor_command_first', true);
                        var skill = c.actor.skills().filter(function (x) { return x.name === 'Run' && c.actor.canUse(x); })[0];
                        if (!skill) return finish('run_unavailable; inspect skills or request method escape', true);
                        var category = choices(ac).filter(function (x) { return x.symbol === 'skill' && x.enabled && ac._list[x.index].ext === skill.stypeId; })[0];
                        if (!category) return finish('run_category_unavailable', true);
                        c.skillId = skill.id; confirm(ac, category.index); c.stage = 1;
                    } else if (c.stage === 1) {
                        var sw = scene()._skillWindow;
                        if (!sw || !sw.active) return finish('run_window_unavailable', true);
                        var index = sw._data.map(function (x) { return x && x.id; }).indexOf(c.skillId);
                        confirm(sw, index); c.stage = 2;
                    } else {
                        var aw = scene()._actorWindow;
                        if (aw && aw.active) {
                            var actorIndex = $gameParty.battleMembers().indexOf(c.actor);
                            confirm(aw, actorIndex);
                        } else if (windows().length) return finish('unexpected_run_target; inspect state', true);
                        log('action', 'Selected Run through the skill menu.'); c.settle = 2;
                    }
                } else {
                    ws.forEach(function (entry) { choices(entry.window).forEach(function (option) { if (option.symbol === 'escape' && option.enabled) found = {w: entry.window, i: option.index}; }); });
                    if (found) { confirm(found.w, found.i); c.settle = 2; }
                    else if (c.stage === 0 && scene()._actorCommandWindow && scene()._actorCommandWindow.active && scene()._actorCommandWindow.isCancelEnabled()) { scene()._actorCommandWindow.processCancel(); c.stage = 1; }
                    else return finish('escape_unavailable', true);
                }
            }
        } catch (e) { finish(String(e.message || e), true); }
    }
    function install() {
        var update = SceneManager.updateScene;
        SceneManager.updateScene = function () {
            if (!active && incoming && !completed) {
                var next = incoming; incoming = null;
                try { start(next); } catch (e) { finish(String(e.message || e), true); }
            }
            if (badge) badge.textContent = steeringHold ? 'Paused for your coaching note' : pauseBetweenActions ? (frozen() ? 'AI assisted: PAUSED · F9 for realtime' : 'AI assisted: running · F9 for realtime') : 'Realtime · F9 for AI assisted pause';
            if (frozen()) return;
            var sentPulse = pulse;
            update.apply(this, arguments);
            if (sentPulse) {
                if (active) active.inputConsumed = active.inputConsumed || sentPulse.consumed;
                if (pulse === sentPulse) pulse = null;
            }
            tick();
            controlContext();
        };
        // Validate at consumption, even if the game changes scene inside an update.
        ['isTriggered', 'isRepeated', 'isPressed'].forEach(function (key) {
            var original = Input[key];
            Input[key] = function (name) {
                if (validPulse() && pulse.key === name) { pulse.consumed = true; return true; }
                return original.apply(this, arguments);
            };
        });
        var direction = Game_Player.prototype.getInputDirection;
        Game_Player.prototype.getInputDirection = function () {
            if (active && active.action.type === 'move') {
                var c = active;
                if (!steeringHold && !c.stepPending && c.moved < c.action.tiles &&
                    scene() === c.initialScene && !SceneManager.isSceneChanging() &&
                    $gameMap.mapId() === c.mapId && mode() === 'overworld' &&
                    !$gameMap.isEventRunning() && !this.isTransferring()) {
                    c.attemptedStep = true;
                    return c.action.direction;
                }
                return 0;
            }
            if (validPulse()) {
                var d = ({down: 2, left: 4, right: 6, up: 8})[pulse.key];
                if (d) { pulse.consumed = true; return d; }
            }
            return direction.apply(this, arguments);
        };
        var executeMove = Game_Player.prototype.executeMove;
        Game_Player.prototype.executeMove = function (d) {
            var result = executeMove.apply(this, arguments);
            if (active && active.action.type === 'move' && active.attemptedStep) {
                if (this.isMovementSucceeded()) { active.stepPending = true; active.attemptedStep = false; }
            }
            return result;
        };
        if (window.document && document.createElement) {
            badge = document.createElement('div');
            badge.style.cssText = 'position:fixed;top:4px;right:4px;z-index:99999;padding:4px 7px;background:rgba(0,0,0,.8);color:#eee;font:12px sans-serif;pointer-events:none';
            document.body.appendChild(badge);
            document.addEventListener('keydown', function (e) {
                if (e.keyCode === 120) { e.preventDefault(); pauseBetweenActions = !pauseBetweenActions; log('harness', pauseBetweenActions ? 'Assisted timing enabled.' : 'Realtime timing enabled.'); }
            });
        }
        var add = Game_Message.prototype.add;
        Game_Message.prototype.add = function (text) { log('dialogue', text); return add.apply(this, arguments); };
        var battleLog = Window_BattleLog.prototype.addText;
        Window_BattleLog.prototype.addText = function (text) { log('battle', text); return battleLog.apply(this, arguments); };
        var escape = BattleManager.processEscape;
        BattleManager.processEscape = function () { var result = escape.apply(this, arguments); log('escape', this._escaped ? 'Escaped' : 'Escape failed'); return result; };
        var animationUpdate = Sprite_Animation.prototype.update;
        Sprite_Animation.prototype.update = function () {
            var playing = this.isPlaying();
            animationUpdate.apply(this, arguments);
            if (playing && !this.isPlaying() && this._animation) {
                var match = /^Coin Flip_(Heads|Tails)(?:_(Heads|Tails))?$/.exec(this._animation.name);
                if (match) log('coin_flip', 'Revealed: ' + match[1] + (match[2] ? ' / ' + match[2] : ''));
            }
        };
        exchange();
    }
    function exchange() {
        var xhr = new XMLHttpRequest(), sent = completed;
        try {
            xhr.open('POST', config.url + '/exchange');
            xhr.setRequestHeader('Content-Type', 'application/json');
            xhr.setRequestHeader('Authorization', 'Bearer ' + config.token);
            xhr.timeout = 3000;
            xhr.onload = function () {
                if (xhr.status === 200) {
                    if (completed === sent) completed = null;
                    try {
                        var response = JSON.parse(xhr.responseText);
                        steeringHold = response.hold === true;
                        if (response.command && !active && !incoming) incoming = response.command;
                        if (steeringHold || response.cancel_id && ((active && active.id === response.cancel_id) || (incoming && incoming.id === response.cancel_id))) {
                            if (!active && incoming) { active = incoming; incoming = null; }
                            if (active && active.action.type !== 'screenshot') finish('interrupted_by_user', true);
                            pulse = null;
                        }
                    } catch (e) { log('bridge', String(e)); }
                }
                setTimeout(exchange, 200);
            };
            xhr.onerror = xhr.ontimeout = function () { setTimeout(exchange, 1000); };
            xhr.send(JSON.stringify({session: session, state: observe(), completed: sent}));
        } catch (e) { setTimeout(exchange, 1000); }
    }
    var boot = window.onload;
    window.onload = function () { install(); if (boot) boot.apply(this, arguments); };
}());
