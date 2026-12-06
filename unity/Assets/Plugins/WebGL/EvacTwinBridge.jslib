// Unity -> web page messages for the EvacTwin dashboard.
// Called from C# in Assets/Scripts/Web/DashboardBridge.cs through [DllImport("__Internal")].
// Only used in Web (WebGL) builds.
mergeInto(LibraryManager.library, {
  EvacTwin_PostToPage: function (typePtr, jsonPtr) {
    var type = UTF8ToString(typePtr);
    var text = UTF8ToString(jsonPtr);
    var data;
    try { data = JSON.parse(text); } catch (e) { data = { raw: text }; }
    var msg = { source: "evactwin-unity", type: type, data: data };

    // 1. Same page (the dashboard loaded Unity with createUnityInstance): call its handler.
    if (typeof window.onEvacTwinUnity === "function") {
      try { window.onEvacTwinUnity(msg); } catch (e) { console.error("[EvacTwin] onEvacTwinUnity failed", e); }
    }
    // 2. Anyone else on the page can listen with window.addEventListener("evactwin-unity", ...).
    window.dispatchEvent(new CustomEvent("evactwin-unity", { detail: msg }));
    // 3. Unity shown inside an <iframe>: pass the message up to the parent page.
    if (window.parent && window.parent !== window) window.parent.postMessage(msg, "*");
  }
});
