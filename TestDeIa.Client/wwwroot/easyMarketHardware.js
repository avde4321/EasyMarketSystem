window.easyMarketHardware = {
    configureAgent() {
        const current = localStorage.getItem("easyMarket.posAgentUrl") ?? "";
        const value = prompt("URL del agente local ESC/POS (solo localhost o 127.0.0.1). Deja vacío para usar impresión web.", current);
        if (value === null) return false;
        if (!value.trim()) { localStorage.removeItem("easyMarket.posAgentUrl"); return true; }
        try {
            const endpoint = new URL(value.trim());
            if (endpoint.protocol !== "http:" || !["localhost", "127.0.0.1"].includes(endpoint.hostname)) return false;
            localStorage.setItem("easyMarket.posAgentUrl", endpoint.href);
            return true;
        } catch { return false; }
    },
    async printTicket(ticket) {
        const allowedHosts = new Set(["localhost", "127.0.0.1"]);
        const configured = localStorage.getItem("easyMarket.posAgentUrl");
        if (configured) {
            try {
                const endpoint = new URL(configured);
                if (allowedHosts.has(endpoint.hostname) && endpoint.protocol === "http:") {
                    const controller = new AbortController();
                    const timeout = setTimeout(() => controller.abort(), 2500);
                    try {
                        const response = await fetch(endpoint.href, {
                            method: "POST", headers: { "Content-Type": "application/json" },
                            body: JSON.stringify({ ...ticket, protocol: "ESC/POS", version: 1 }),
                            signal: controller.signal
                        });
                        if (response.ok) return "agent";
                    } finally { clearTimeout(timeout); }
                }
            } catch { /* Agente no instalado/no disponible: seguir con impresión web. */ }
        }

        const esc = value => String(value ?? "").replace(/[&<>\"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;" }[c]));
        const rows = (ticket.lineas ?? []).map(x => `<tr><td>${esc(x.descripcion)}<br>${Number(x.cantidad).toFixed(2)} x</td><td>${Number(x.total).toFixed(2)}</td></tr>`).join("");
        const payments = (ticket.pagos ?? []).map(x => `<div>${esc(x.medioPago)} ${esc(x.referencia)} <b>${Number(x.monto).toFixed(2)}</b></div>`).join("");
        const frame = document.createElement("iframe");
        frame.style.cssText = "position:fixed;width:0;height:0;border:0;left:-10000px;";
        document.body.appendChild(frame);
        const doc = frame.contentDocument;
        doc.open();
        doc.write(`<!doctype html><html><head><title>Ticket ${esc(ticket.numeroDocumento)}</title><style>body{font:12px monospace;width:72mm;margin:0;padding:3mm}table{width:100%;border-collapse:collapse}td{padding:3px 0;border-bottom:1px dashed #888}td:last-child{text-align:right}h3,p{text-align:center}hr{border:0;border-top:1px dashed #555}</style></head><body><h3>EasyMarket Systems</h3><div>${esc(ticket.numeroDocumento)}</div><div>${new Date(ticket.fecha).toLocaleString()}</div><div>Cliente: ${esc(ticket.cliente)}</div><hr><table>${rows}</table><hr>${payments}<hr><b>TOTAL: ${Number(ticket.total).toFixed(2)}</b><p>Gracias por su compra</p></body></html>`);
        doc.close();
        frame.contentWindow.focus();
        frame.contentWindow.print();
        setTimeout(() => frame.remove(), 1000);
        return "web";
    }
};
