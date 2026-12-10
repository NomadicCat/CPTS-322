mergeInto(LibraryManager.library, {
  MysteriumVerifyPlayer: function (objectNamePtr, proxyUrlPtr, siteKeyPtr) {
    var objectName = UTF8ToString(objectNamePtr);
    var proxyUrl = UTF8ToString(proxyUrlPtr);
    var siteKey = UTF8ToString(siteKeyPtr);
    var overlay = document.createElement("div");
    overlay.style.cssText = "position:fixed;inset:0;z-index:2147483647;background:#111e;color:white;display:flex;align-items:center;justify-content:center;font:18px sans-serif";
    var panel = document.createElement("div");
    panel.style.cssText = "padding:24px;background:#222;text-align:center;max-width:90vw";
    var heading = document.createElement("p");
    heading.textContent = "Verify to start your case";
    var notice = document.createElement("p");
    notice.style.cssText = "font-size:14px;max-width:340px";
    notice.textContent = "Cloudflare verifies this browser to protect the game's AI allowance. Your game dialogue is sent to the game server and OpenAI.";
    var widget = document.createElement("div");
    var cancel = document.createElement("button");
    cancel.textContent = "Cancel";
    cancel.style.cssText = "margin-top:16px;padding:8px 20px";
    panel.appendChild(heading);
    panel.appendChild(notice);
    panel.appendChild(widget);
    panel.appendChild(cancel);
    overlay.appendChild(panel);
    document.body.appendChild(overlay);
    var done = false;
    var widgetId;
    var timeout;
    var controller = new AbortController();
    function finish(result) {
      if (done) return;
      done = true;
      clearTimeout(timeout);
      controller.abort();
      if (widgetId !== undefined && window.turnstile) window.turnstile.remove(widgetId);
      overlay.remove();
      SendMessage(objectName, "OnWebSession", JSON.stringify(result));
    }
    cancel.onclick = function () { finish({ error: "Player verification was canceled." }); };
    timeout = setTimeout(function () { finish({ error: "Player verification timed out. Please try again." }); }, 150000);
    function render() {
      if (done) return;
      try {
        widgetId = window.turnstile.render(widget, {
          sitekey: siteKey,
          action: "mysterium_session",
          callback: function (token) {
            heading.textContent = "Verifying...";
            fetch(proxyUrl + "/session", {
              method: "POST",
              credentials: "omit",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify({ turnstileToken: token }),
              signal: controller.signal
            }).then(function (response) {
              if (!response.ok) {
                if (response.status === 429) throw new Error("Player verification allowance reached. Try again later.");
                throw new Error("The game server could not verify this browser (HTTP " + response.status + ").");
              }
              return response.json();
            }).then(finish).catch(function (error) {
              finish({ error: error.message || "Player verification failed." });
            });
          },
          "error-callback": function () { finish({ error: "Browser verification failed. Check your connection or privacy settings." }); },
          "expired-callback": function () { finish({ error: "Browser verification expired. Start the case again." }); },
          "timeout-callback": function () { finish({ error: "Browser verification timed out. Start the case again." }); }
        });
      } catch (error) {
        finish({ error: "Unable to display browser verification. Check the public Turnstile site key." });
      }
    }
    function start() {
      if (done) return;
      if (window.turnstile) {
        render();
      } else {
        var script = document.createElement("script");
        script.src = "https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit";
        script.async = true;
        script.onload = render;
        script.onerror = function () { finish({ error: "Unable to load browser verification. Check your connection or content blocker." }); };
        document.head.appendChild(script);
      }
    }
    // A body overlay cannot appear above a fullscreen Unity canvas.
    if (document.fullscreenElement) {
      document.exitFullscreen().then(start, function () {
        finish({ error: "Leave fullscreen mode and start the case again to verify." });
      });
    } else {
      start();
    }
  }
});
