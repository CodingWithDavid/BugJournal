window.bugJournal = {
    getTheme: function () {
        try {
            return localStorage.getItem('bj-theme') || 'light';
        } catch {
            return 'light';
        }
    },
    setTheme: function (theme) {
        const isDark = theme === 'dark';
        document.documentElement.classList.toggle('dark', isDark);
        try {
            localStorage.setItem('bj-theme', isDark ? 'dark' : 'light');
        } catch {
            // ignore storage failures
        }
        return isDark ? 'dark' : 'light';
    },
    initTheme: function () {
        const theme = this.getTheme();
        document.documentElement.classList.toggle('dark', theme === 'dark');
        return theme;
    },
    copyText: async function (text) {
        if (!navigator.clipboard) {
            return false;
        }
        await navigator.clipboard.writeText(text || '');
        return true;
    },
    downloadFile: function (fileName, contentType, content) {
        const blob = new Blob([content], { type: contentType });
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
        URL.revokeObjectURL(url);
    }
};

window.bugJournal.initTheme();
