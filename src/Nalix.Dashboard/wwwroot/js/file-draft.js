// A download that is written piece by piece. Every piece becomes a Blob at once, which the browser may keep on disk,
// so a large file fills neither the app's memory nor this page's.
export function begin() {
  let parts = [];
  return {
    append(bytes) { parts.push(new Blob([bytes])); },
    save(fileName, contentType) {
      const url = URL.createObjectURL(new Blob(parts, { type: contentType }));
      const a = document.createElement("a");
      a.href = url;
      a.download = fileName;
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 60000);
    },
    drop() { parts = []; }
  };
}
