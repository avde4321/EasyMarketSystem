window.easyMarketPosOffline = (() => {
    const dbName = "EasyMarketPosOffline";
    const version = 2;
    const stores = {
        catalogoCache: "catalogoCache",
        ventasCola: "ventasCola",
        clientesCache: "clientesCache"
    };

    function validCompanyId(id) {
        return typeof id === "string" && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id)
            && id !== "00000000-0000-0000-0000-000000000000";
    }

    function openDb() {
        return new Promise((resolve, reject) => {
            const request = indexedDB.open(dbName, version);
            request.onupgradeneeded = () => {
                const db = request.result;
                if (!db.objectStoreNames.contains(stores.catalogoCache)) {
                    const store = db.createObjectStore(stores.catalogoCache, { keyPath: "productoId" });
                    store.createIndex("codigoBarra", "codigoBarra", { unique: false });
                    store.createIndex("bodegaId", "bodegaId", { unique: false });
                }

                if (!db.objectStoreNames.contains(stores.ventasCola)) {
                    const store = db.createObjectStore(stores.ventasCola, { keyPath: "localQueueId" });
                    store.createIndex("fechaHoraLocal", "fechaHoraLocal", { unique: false });
                    store.createIndex("estadoLocal", "estadoLocal", { unique: false });
                }

                if (!db.objectStoreNames.contains(stores.clientesCache)) {
                    db.createObjectStore(stores.clientesCache, { keyPath: "clienteId" });
                }
            };
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    }

    async function withStore(storeName, mode, action) {
        const db = await openDb();
        return new Promise((resolve, reject) => {
            const transaction = db.transaction(storeName, mode);
            const store = transaction.objectStore(storeName);
            const result = action(store);
            transaction.oncomplete = () => resolve(result);
            transaction.onerror = () => reject(transaction.error);
        });
    }

    function requestToPromise(request) {
        return new Promise((resolve, reject) => {
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    }

    return {
        isOnline: () => navigator.onLine,
        saveCatalogo: async (catalogo, empresaId) => {
            const cacheEmpresaId = catalogo?.empresaId || empresaId;
            if (!validCompanyId(cacheEmpresaId) || (empresaId && cacheEmpresaId.toLowerCase() !== empresaId.toLowerCase()))
                throw new Error("No se puede guardar caché POS sin una empresa válida y coincidente.");
            const db = await openDb();
            await new Promise((resolve, reject) => {
                const transaction = db.transaction([stores.catalogoCache, stores.clientesCache], "readwrite");
                const productsStore = transaction.objectStore(stores.catalogoCache);
                const clientsStore = transaction.objectStore(stores.clientesCache);
                productsStore.clear();
                clientsStore.clear();
                (catalogo?.productos || catalogo || []).forEach((item) => productsStore.put({ ...item, empresaId: cacheEmpresaId }));
                (catalogo?.clientes || []).filter((item) => item?.clienteId).forEach((item) => clientsStore.put({ ...item, empresaId: cacheEmpresaId }));
                transaction.oncomplete = () => resolve();
                transaction.onerror = () => reject(transaction.error);
                transaction.onabort = () => reject(transaction.error);
            });
        },
        getClientes: async (empresaId) => {
            if (!validCompanyId(empresaId)) return [];
            const db = await openDb();
            const transaction = db.transaction(stores.clientesCache, "readonly");
            const clients = await requestToPromise(transaction.objectStore(stores.clientesCache).getAll());
            return clients.filter((item) => item.empresaId?.toLowerCase() === empresaId.toLowerCase());
        },
        getCatalogo: async (empresaId) => {
            if (!validCompanyId(empresaId)) return [];
            const db = await openDb();
            const transaction = db.transaction(stores.catalogoCache, "readonly");
            const products = await requestToPromise(transaction.objectStore(stores.catalogoCache).getAll());
            return products.filter((item) => item.empresaId?.toLowerCase() === empresaId.toLowerCase());
        },
        enqueueVenta: async (venta) => {
            if (!validCompanyId(venta?.empresaId)) throw new Error("Venta sin empresa válida.");
            await withStore(stores.ventasCola, "readwrite", (store) => store.put(venta));
        },
        getVentasPendientes: async (empresaId) => {
            if (!validCompanyId(empresaId)) return [];
            const db = await openDb();
            const transaction = db.transaction(stores.ventasCola, "readonly");
            const ventas = await requestToPromise(transaction.objectStore(stores.ventasCola).getAll());
            return ventas.filter((item) => item.empresaId?.toLowerCase() === empresaId.toLowerCase())
                .sort((a, b) => String(a.fechaHoraLocal).localeCompare(String(b.fechaHoraLocal)));
        },
        removeVenta: async (localQueueId) => {
            await withStore(stores.ventasCola, "readwrite", (store) => store.delete(localQueueId));
        },
        updateVentaState: async (localQueueId, state, message) => {
            await withStore(stores.ventasCola, "readwrite", (store) => {
                const request = store.get(localQueueId);
                request.onsuccess = () => {
                    if (!request.result) return;
                    const sale = request.result;
                    sale.estadoLocal = state;
                    sale.ultimoError = message || null;
                    sale.intentosSincronizacion = (sale.intentosSincronizacion || 0) + 1;
                    store.put(sale);
                };
            });
        },
        clearVentas: async () => {
            await withStore(stores.ventasCola, "readwrite", (store) => store.clear());
        },
        registerNetworkHandlers: (dotNetRef) => {
            const onlineHandler = () => dotNetRef.invokeMethodAsync("OnBrowserOnline");
            const offlineHandler = () => dotNetRef.invokeMethodAsync("OnBrowserOffline");
            window.addEventListener("online", onlineHandler);
            window.addEventListener("offline", offlineHandler);
            return {
                dispose: () => {
                    window.removeEventListener("online", onlineHandler);
                    window.removeEventListener("offline", offlineHandler);
                }
            };
        }
    };
})();
