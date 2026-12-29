// Unity already unlocks Web Audio on touch and mouse events.
// Also allow a keyboard-first launch and resuming with P.
mergeInto(LibraryManager.library, {
  PieRat_OpenRoom: function (manual) {
    return window.Party ? window.Party.show(manual) : 0;
  },
  PieRat_Send: function (data) {
    window.Party.send(UTF8ToString(data));
  },
  PieRat_Poll: function () {
    var msg = window.Party.poll();
    if (!msg) return 0;
    var n = lengthBytesUTF8(msg) + 1, ptr = _malloc(n);
    stringToUTF8(msg, ptr, n);
    return ptr;
  },
  PieRat_ShowControls: function (combat) {
    var strip = document.getElementById('bindings');
    if (strip) strip.classList.toggle('classic', !combat);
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
    window.addEventListener('keydown', unlock, true);
    Module.deinitializers.push(function () {
      window.removeEventListener('keydown', unlock, true);
    });
  }
});
