window.meuralStorage = {
    load: key => JSON.parse(localStorage.getItem(key)),
    save: (key, value) => localStorage.setItem(key, JSON.stringify(value))
};
window.meuralMedia = {
    create: async (stream, type) => URL.createObjectURL(new Blob([await stream.arrayBuffer()], { type })),
    release: url => URL.revokeObjectURL(url),
    download: url => {
        const link = document.createElement("a");
        link.href = url;
        link.download = "";
        document.body.append(link);
        link.click();
        link.remove();
    }
};
