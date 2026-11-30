// Native HTML anchor link overlay for Unity WebGL (itch.io iframe safe).
// Clicking a native <a target="_blank" rel="noopener noreferrer"> is a direct browser user gesture,
// so Chrome/Safari/Firefox will not block the Midtrans checkout tab as a popup.
mergeInto(LibraryManager.library, {
  NCG_OpenCheckoutOverlay: function (urlPtr, labelPtr) {
    var url = UTF8ToString(urlPtr);
    var label = UTF8ToString(labelPtr) || "OPEN MIDTRANS CHECKOUT";
    if (!url || !/^https?:\/\//i.test(url)) return;

    var existing = document.getElementById("ncg-checkout-overlay");
    if (existing && existing.parentNode) existing.parentNode.removeChild(existing);

    var wrap = document.createElement("div");
    wrap.id = "ncg-checkout-overlay";
    wrap.style.position = "fixed";
    wrap.style.left = "50%";
    wrap.style.bottom = "18px";
    wrap.style.transform = "translateX(-50%)";
    wrap.style.zIndex = "99999";
    wrap.style.display = "flex";
    wrap.style.alignItems = "center";
    wrap.style.gap = "10px";
    wrap.style.padding = "10px 14px";
    wrap.style.borderRadius = "10px";
    wrap.style.background = "rgba(18, 20, 38, 0.96)";
    wrap.style.border = "2px solid #38b6ff";
    wrap.style.boxShadow = "0 6px 24px rgba(0,0,0,0.55)";
    wrap.style.fontFamily = "system-ui, -apple-system, sans-serif";

    var link = document.createElement("a");
    link.href = url;
    link.target = "_blank";
    link.rel = "noopener noreferrer";
    link.textContent = label;
    link.style.display = "inline-block";
    link.style.padding = "10px 18px";
    link.style.borderRadius = "7px";
    link.style.background = "#1d8fe1";
    link.style.color = "#ffffff";
    link.style.fontWeight = "700";
    link.style.fontSize = "15px";
    link.style.textDecoration = "none";
    link.style.cursor = "pointer";

    var closeBtn = document.createElement("button");
    closeBtn.type = "button";
    closeBtn.textContent = "✕";
    closeBtn.style.padding = "8px 11px";
    closeBtn.style.borderRadius = "7px";
    closeBtn.style.border = "none";
    closeBtn.style.background = "#4c2a3a";
    closeBtn.style.color = "#ffffff";
    closeBtn.style.fontWeight = "700";
    closeBtn.style.cursor = "pointer";
    closeBtn.onclick = function () {
      if (wrap.parentNode) wrap.parentNode.removeChild(wrap);
    };

    wrap.appendChild(link);
    wrap.appendChild(closeBtn);
    document.body.appendChild(wrap);
  },

  NCG_CloseCheckoutOverlay: function () {
    var existing = document.getElementById("ncg-checkout-overlay");
    if (existing && existing.parentNode) existing.parentNode.removeChild(existing);
  }
});
