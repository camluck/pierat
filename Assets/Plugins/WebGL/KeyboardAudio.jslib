// Unity already unlocks Web Audio on touch and mouse events.
// Also allow a keyboard-first launch and resuming with P.
mergeInto(LibraryManager.library, {
  Vector_UnlockOnKey__deps: ['$WEBAudio'],
  Vector_UnlockOnKey: function () {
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
