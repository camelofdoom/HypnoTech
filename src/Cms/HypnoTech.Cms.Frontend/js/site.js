// Please see documentation at https://docs.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

(function () {
    // Sidebar Toggle Script.
    $("#menu-toggle").click(function (e) {
        e.preventDefault();
        $("#wrapper").toggleClass("toggled");

        Cookies.set("sidebartoggled", $("#wrapper").hasClass("toggled") ? "yes" : "no");
    });

    $('[data-toggle="tooltip"]').tooltip()

    setTimeout(function () {
        $("[role='alert']").fadeTo(500, 500).slideUp(500);
    }, 3000);

    var hash = window.location.hash;
    hash && $('ul.nav a[href="' + hash + '"]').tab('show');

    if ($(".nav-tabs").length > 0) {
        $('.nav-tabs a').click(function (e) {
            $(this).tab('show');
            var scrollmem = $('body').scrollTop();
            window.location.hash = this.hash;
            $('html,body').scrollTop(scrollmem);
        });

        var hash = window.location.hash;
        $('.nav-tabs a[href="' + hash + '"]').tab('show');
    }
})();

// Reuse the authenticated, antiforgery-protected form. Preview never uploads files.
document.querySelectorAll("[data-seo-editor]").forEach(editor => {
    const button = editor.querySelector("[data-refresh-preview]");
    const form = editor.closest("form");
    const error = editor.querySelector("[data-preview-error]");
    button.addEventListener("click", async () => {
        button.disabled = true;
        try {
            window.tinymce?.triggerSave();
            const body = new FormData(form);
            body.delete("Files");
            const response = await fetch(form.action + "?previewSeo=true", { method: "POST", body });
            if (!response.ok) throw new Error();
            const result = await response.json();
            const preview = result.preview;
            editor.querySelector("[data-preview-title]").textContent = preview.title;
            editor.querySelector("[data-preview-description]").textContent = preview.description || "";
            editor.querySelector("[data-preview-count]").textContent = preview.length;
            editor.querySelector("[data-preview-warnings]").replaceChildren(...preview.warnings.map(message => {
                const item = document.createElement("li");
                item.textContent = message;
                return item;
            }));
            error.textContent = result.error || "";
        } catch {
            error.textContent = "Preview unavailable. Check your connection and try again.";
        } finally {
            button.disabled = false;
        }
    });
});
