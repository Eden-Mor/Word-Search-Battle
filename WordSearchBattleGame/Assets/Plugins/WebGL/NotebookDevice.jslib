// The browser's light/dark preference, for the "Match my device" paper (NotebookTheme / DeviceColorScheme).
mergeInto(LibraryManager.library, {
  NbPrefersDark: function () {
    return (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) ? 1 : 0;
  },

  // Calls cb(1) for dark or cb(0) for light whenever the preference changes.
  NbWatchColorScheme: function (cb) {
    if (!window.matchMedia)
      return;

    var query = window.matchMedia('(prefers-color-scheme: dark)');
    var onChange = function (e) {
      {{{ makeDynCall('vi', 'cb') }}}(e.matches ? 1 : 0);
    };

    if (query.addEventListener)
      query.addEventListener('change', onChange);
    else if (query.addListener)
      query.addListener(onChange);
  }
});
