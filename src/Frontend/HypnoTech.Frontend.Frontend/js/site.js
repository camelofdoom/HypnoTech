//site.js
(function () {
    var router = new Navigo(window.location.origin, false, '#');
    var resolvingHistory = true;
    var activeRequest;
    var managed = '[data-hypnotech-meta]';
    var managedLayout = !!document.head.querySelector(managed);

    function executePageScript(script) {
        if (script && window[script] && window[script].execute) {
            window[script].execute();
        }
    }

    function requireValue(condition) {
        if (!condition) throw new Error('Invalid partial response');
    }

    function publicUrl(value) {
        requireValue(typeof value === 'string');
        var url = new URL(value);
        requireValue((url.protocol === 'https:' || url.protocol === 'http:') && !url.username && !url.password);
        return value;
    }

    function isObject(value) {
        return value && typeof value === 'object' && !Array.isArray(value);
    }

    function optionalText(value) {
        return value === null || typeof value === 'string';
    }

    // Build and validate before replacing anything. Never interpret head data as markup.
    function buildHead(metadata) {
        var fragment = document.createDocumentFragment();
        function element(tag, attributes) {
            var node = document.createElement(tag);
            node.setAttribute('data-hypnotech-meta', '');
            Object.keys(attributes).forEach(function (key) {
                requireValue(typeof attributes[key] === 'string');
                node.setAttribute(key, attributes[key]);
            });
            fragment.appendChild(node);
            return node;
        }

        requireValue(isObject(metadata) && typeof metadata.title === 'string' && isObject(metadata.alternates) &&
            isObject(metadata.openGraph) && isObject(metadata.twitter) && Array.isArray(metadata.jsonLd));
        element('title', {}).textContent = metadata.title;
        if (metadata.description != null) element('meta', { name: 'Description', content: metadata.description });
        if (metadata.robots != null) element('meta', { name: 'robots', content: metadata.robots });
        if (metadata.canonicalUrl != null) element('link', { rel: 'canonical', href: publicUrl(metadata.canonicalUrl) });
        Object.keys(metadata.alternates).forEach(function (language) {
            element('link', { rel: 'alternate', hreflang: language, href: publicUrl(metadata.alternates[language]) });
        });
        Object.keys(metadata.openGraph).forEach(function (key) {
            requireValue(key.startsWith('og:'));
            element('meta', { property: key, content: metadata.openGraph[key] });
        });
        Object.keys(metadata.twitter).forEach(function (key) {
            requireValue(key.startsWith('twitter:'));
            element('meta', { name: key, content: metadata.twitter[key] });
        });
        metadata.jsonLd.forEach(function (item) {
            requireValue(isObject(item));
            element('script', { type: 'application/ld+json' }).textContent = JSON.stringify(item).replace(/</g, '\\u003c');
        });
        return fragment;
    }

    function updateHead(data) {
        if (managedLayout) {
            var head = buildHead(data.metadata || {
                title: legacyTitle(data), description: data.description, canonicalUrl: data.canonicalUrl,
                alternates: {}, openGraph: {}, twitter: {}, jsonLd: []
            });
            document.head.querySelectorAll(managed).forEach(function (node) { node.remove(); });
            document.head.appendChild(head);
            return;
        }

        // Existing layouts own their tags and use the original five response fields.
        document.title = legacyTitle(data);
        function update(selector, tag, key, name, attribute, value) {
            var node = document.head.querySelector(selector);
            if (!value) {
                if (node) node.remove();
                return;
            }
            if (!node) {
                node = document.createElement(tag);
                node.setAttribute(key, name);
                document.head.appendChild(node);
            }
            node.setAttribute(attribute, value);
        }
        update('link[rel="canonical"]', 'link', 'rel', 'canonical', 'href', data.canonicalUrl);
        update('meta[name="description" i]', 'meta', 'name', 'Description', 'content', data.description);
    }

    function legacyTitle(data) {
        var site = document.getElementById('site-name');
        return (data.title || '') + (site && site.value ? ' - ' + site.value : '');
    }

    function getPage() {
        if (resolvingHistory) return;

        // Navigo has already committed the location. Preserve escaped path segments and query values.
        var url = new URL(window.location.href);
        var request = new XMLHttpRequest();
        activeRequest = request;
        request.open('GET', url.href, true);
        request.setRequestHeader('X-Partial-Request', '');
        request.onerror = function () {
            if (request === activeRequest) window.location.assign(url.href);
        };
        request.onload = function () {
            if (request !== activeRequest) return;
            try {
                requireValue(request.status === 200 || request.status === 404 || request.status === 500);
                var target = new URL(request.responseURL || url.href);
                requireValue(target.origin === url.origin);
                var data = JSON.parse(request.responseText);
                var content = document.getElementById('content');
                requireValue(content && isObject(data) && typeof data.html === 'string' &&
                    optionalText(data.title) && optionalText(data.canonicalUrl) &&
                    optionalText(data.description) && optionalText(data.script) &&
                    (data.metadata === undefined || isObject(data.metadata)));
                if (data.canonicalUrl) publicUrl(data.canonicalUrl);
                updateHead(data);
                // Follow actual redirects only. A product's canonical can intentionally omit its selected option.
                if (target.pathname !== url.pathname || target.search !== url.search) {
                    history.replaceState(history.state, '', target.href);
                    resolvingHistory = true;
                    try { router.resolve(); } finally { resolvingHistory = false; }
                }
                window.scrollTo(0, 0);
                content.innerHTML = data.html;
                router.updatePageLinks();
                if (request === activeRequest) executePageScript(data.script);
                if (request === activeRequest) events.trigger('page-loaded');
                if (request === activeRequest) notifyView();
            } catch (error) {
                request.onerror();
            }
        };
        request.send();
    }

    function notifyView() {
        events.notify('page:viewed');
        if (document.querySelector('#content [data-hypnotech-product]')) {
            events.notify('product:viewed');
        }
    }

    router.on(/.*/, getPage).resolve();
    resolvingHistory = false;

    $(document).ready(function () {
        executePageScript(document.getElementById('page-script').value);
        if (!activeRequest) notifyView();
    });
}());
