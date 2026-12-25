// PDF 開啟輔助：Base64 → Blob → ObjectURL → 新分頁
// 避免直接使用超長 data: URI（部分瀏覽器有長度上限）
window.hsnPdfHelper = {
    /**
     * 以新分頁開啟 Base64 編碼的 PDF
     * @param {string} base64 - PDF 檔案內容（Base64 字串，不含 data: 前綴）
     * @returns {boolean} 是否成功開啟新分頁（false 通常為彈出視窗被攔截）
     */
    openPdfFromBase64: function (base64) {
        if (!base64) {
            return false;
        }

        var byteCharacters = atob(base64);
        var byteArray = new Uint8Array(byteCharacters.length);
        for (var i = 0; i < byteCharacters.length; i++) {
            byteArray[i] = byteCharacters.charCodeAt(i);
        }

        var blob = new Blob([byteArray], { type: "application/pdf" });
        var blobUrl = URL.createObjectURL(blob);

        var newWindow = window.open(blobUrl, "_blank");

        // 延遲釋放 ObjectURL，確保新分頁已載入完成
        setTimeout(function () {
            URL.revokeObjectURL(blobUrl);
        }, 60000);

        return newWindow !== null;
    }
};
