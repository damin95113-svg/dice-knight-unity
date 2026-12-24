// 밸런스 랩 (웹 페이지) ↔ 게임. 페이지가 window.dkLive 를 두면 게임이 준비·상태를 알린다. 없으면 아무 일도 안 한다 (일반 웹판).
mergeInto(LibraryManager.library, {
  DKLiveReady: function () { try { if (window.dkLive && window.dkLive.ready) window.dkLive.ready(); } catch (e) {} },
  DKLiveState: function (s) { try { if (window.dkLive && window.dkLive.state) window.dkLive.state(UTF8ToString(s)); } catch (e) {} },
  DKLiveResult: function (s) { try { if (window.dkLive && window.dkLive.result) window.dkLive.result(UTF8ToString(s)); } catch (e) {} }
});
