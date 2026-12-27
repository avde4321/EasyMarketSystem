(() => {
    const key = 'easymarket-theme';
    const set = value => {
        const theme = value === 'dark' ? 'dark' : 'light';
        document.documentElement.dataset.theme = theme;
        try { localStorage.setItem(key, theme); } catch { /* storage may be unavailable */ }
    };
    let saved;
    try { saved = localStorage.getItem(key); } catch { /* use light */ }
    document.documentElement.dataset.theme = saved === 'dark' ? 'dark' : 'light';
    window.emTheme = { get: () => document.documentElement.dataset.theme, set };
})();
