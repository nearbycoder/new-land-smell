// What the browser build needs from the page: IndexedDB flush, an instant copy of the save for closing tabs, page switches, reports for the tests.
mergeInto(LibraryManager.library, {
  $nls: {
    busy: false, again: false, hooked: false,
    text: function (s) { s = s || ''; var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p; },
    flush: function () {
      if (nls.busy) { nls.again = true; return; } nls.busy = true;
      FS.syncfs(false, function (e) { nls.busy = false; if (e) console.warn('save: ' + e); if (nls.again) { nls.again = false; nls.flush(); } });
    }
  },
  NlsFlush__deps: ['$nls'],
  NlsFlush: function () { try { nls.flush(); } catch (e) { console.warn('save: ' + e); } },
  // localStorage is written before the tab dies, IndexedDB may not be. Eight games share this origin, so the key carries the path.
  NlsPut: function (key, val) { try { var k = UTF8ToString(key), v = UTF8ToString(val); if (v) localStorage.setItem(k, v); else localStorage.removeItem(k); return 1; } catch (e) { return 0; } },
  NlsGet__deps: ['$nls'],
  NlsGet: function (key) { var s = ''; try { s = localStorage.getItem(UTF8ToString(key)) || ''; } catch (e) {} return nls.text(s); },
  NlsQuery__deps: ['$nls'],
  NlsQuery: function () { return nls.text(location.search + (location.hash.indexOf('=') > 0 ? '&' + location.hash.slice(1) : '')); },
  NlsCalm: function () { try { return matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0; } catch (e) { return 0; } },
  // The page keeps its picture up until the first scene is really drawn.
  NlsShown: function () { try { if (window.kit && kit.shown) kit.shown(); } catch (e) {} },
  NlsHook__deps: ['$nls'],
  NlsHook: function () {
    if (nls.hooked) return; nls.hooked = true;
    var tell = function (s) { try { SendMessage('Main', 'Hidden', s); } catch (e) {} };
    document.addEventListener('visibilitychange', function () { tell(document.hidden ? '1' : '0'); });
    window.addEventListener('pagehide', function () { tell('1'); });
    window.nls = { cmd: function (s) { SendMessage('Main', 'Cmd', s); return window.nlsStats; } };
  },
  // key "pilot" -> window.nlsPilot (kept as an object), "stats" -> window.nlsStats, "shot" -> window.nlsShot
  NlsReport: function (key, json) { var k = UTF8ToString(key), s = UTF8ToString(json), v; try { v = JSON.parse(s); } catch (e) { v = s; } window['nls' + k.charAt(0).toUpperCase() + k.slice(1)] = v; },
  NlsCopy: function (txt) { var s = UTF8ToString(txt); try { navigator.clipboard.writeText(s); return 1; } catch (e) { return 0; } }
});
