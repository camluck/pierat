// Unity already unlocks Web Audio on touch and mouse events.
// Also allow a keyboard-first launch and resuming with P.
mergeInto(LibraryManager.library, {
  PieRat_OpenRoom: function (manual) {
    return window.Party ? window.Party.show(manual) : 0;
  },
  PieRat_Send: function (data) {
    window.Party.send(UTF8ToString(data));
  },
  PieRat_DockFrame: function (address) {
    var dock = document.getElementById('party-dock');
    if (!dock || !dock.offsetHeight) return;
    var frame = dock.getBoundingClientRect();
    var screen = document.getElementById('unity-canvas').getBoundingClientRect();
    if (!screen.width || !screen.height) return;
    var i = address >> 2;
    HEAPF32[i] = (frame.left - screen.left) / screen.width;
    HEAPF32[i+1] = (screen.bottom - frame.bottom) / screen.height;
    HEAPF32[i+2] = frame.width / screen.width;
    HEAPF32[i+3] = frame.height / screen.height;
    HEAPF32[i+4] = window.dockTurn || 0;
  },
  PieRat_Poll: function () {
    var msg = window.Party.poll();
    if (!msg) return 0;
    var n = lengthBytesUTF8(msg) + 1, ptr = _malloc(n);
    stringToUTF8(msg, ptr, n);
    return ptr;
  },
  PieRat_ShowControls: function (combat, page, online) {
    if (window.showRaceKeys) window.showRaceKeys(page, online);
    var strip = document.getElementById('bindings');
    if (strip) {
      strip.classList.toggle('classic', !combat);
      strip.classList.toggle('freeride', combat === 2);
      strip.classList.toggle('team', combat === 3);
    }
  },
  // A complete press and release can fall between Unity frames. Collect
  // mousedown edges here and keep held attacks on Unity's normal input.
  Rivet_ReadButtons: function () {
    var bits = Module['rivetPress'] || 0;
    Module['rivetPress'] = 0;
    return bits;
  },
  PieRat_UnlockOnKey__deps: ['$WEBAudio'],
  PieRat_UnlockOnKey: function () {
    function unlock(event) {
      if (event.repeat || !event.isTrusted) return;
      var context = WEBAudio.audioContext;
      if (context && (context.state === 'suspended' || context.state === 'interrupted')) {
        context.resume().catch(function () {});
      }
    }
    var surface = document.getElementById('unity-canvas');
    function press(e) {
      if (e.button === 0 || e.button === 2)
        Module['rivetPress'] = (Module['rivetPress'] || 0) | (e.button === 0 ? 1 : 2);
    }
    function clear() { Module['rivetPress'] = 0; }
    if (surface) surface.addEventListener('mousedown', press, true);
    window.addEventListener('blur', clear);
    window.addEventListener('keydown', unlock, true);
    Module.deinitializers.push(function () {
      if (surface) surface.removeEventListener('mousedown', press, true);
      window.removeEventListener('blur', clear);
      window.removeEventListener('keydown', unlock, true);
    });
  }
});
