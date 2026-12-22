// Add Stylesheets
// The integrity values belong to the exact versions in the URLs; update both together.
hljs_addStylesheet('https://cdn.jsdelivr.net/npm/@highlightjs/cdn-assets@11.6.0/styles/vs.min.css', 'highlight-light', null,
    'sha384-Ao8ogxjh8YOpD0QuD98ftM0JgunR9NBRo18vvW76DgMR3Ek/XScY5KdUdV1Ams5S');
hljs_addStylesheet('https://cdn.jsdelivr.net/npm/@highlightjs/cdn-assets@11.6.0/styles/vs2015.min.css', 'highlight-dark', 'disabled',
    'sha384-BE+nmfgoK1j3fBxbLI64Jzf52Mx/QAyw+4O7GyPYevJnAyrljCoRtQkYNfCfuWPF');

hljs_addInlineStylesheet(`pre[class~="snippet"] {
    --font-monospace: "courier";
    --type-ramp-base-font-variations: unset;
    font-weight: bold;
    }`);

// Add Scripts
const highlight = hljs_addJavaScript('https://cdn.jsdelivr.net/npm/@highlightjs/cdn-assets@11.6.0/highlight.min.js',
    'sha384-y998j0w+cOeHjdSNGsL3hnvm+lFlNBHvX+s7DRUlDNd6haj2ucIwtOrdX4nSMewo');

// Add custom code
highlight.onload = () => {
    hljs_addJavaScript('https://cdn.jsdelivr.net/npm/highlightjs-cshtml-razor@2.1.1/dist/cshtml-razor.min.js',
        'sha384-mS0AlmntIxV6oQbN7R5cSoGms58KGyIjgUaw/R4f52so2qzxEwW2AmFWVQe10wpQ');

    // Switch highlight Dark/Light theme
    const theme = document.querySelector('loading-theme > fluent-design-theme');
    if (theme != null) {
        theme.addEventListener('onchange', (e) => {
            if (e.detail.name == 'mode') {
                if (e.detail.newValue === 'undefined') return;
                const isDark = e.detail.newValue.includes('dark');
                hljs_ColorSwitcher(isDark);
            }
        });
    }

    // Detect system theme changing
    window.matchMedia('(prefers-color-scheme: dark)')
        .addEventListener('change', (e) => {
            hljs_ColorSystem();
        });

    // First/default theme
    hljs_ColorSystem();
}
function hljs_ColorSystem() {
    const theme = document.querySelector('loading-theme > fluent-design-theme');
    if (theme != null) {
        const mode = theme.getAttribute('mode');
        if (mode == null || mode === 'null') {
            const isSystemDark = window.matchMedia?.('(prefers-color-scheme: dark)')?.matches;
            hljs_ColorSwitcher(isSystemDark);
        }
    }
}

function hljs_ColorSwitcher(isDark) {
    const darkCss = document.querySelector('link[title="highlight-dark"]');
    const lightCss = document.querySelector('link[title="highlight-light"]');

    if (isDark) {
        darkCss.removeAttribute("disabled");
        lightCss.setAttribute("disabled", "disabled");
    }
    else {
        lightCss.removeAttribute("disabled");
        darkCss.setAttribute("disabled", "disabled");
    }
}

// Add a <script> to the <body> element
function hljs_addJavaScript(src, integrity) {
    const script = document.createElement('script');
    script.type = 'text/javascript';
    // Both must be set before the source, so the browser checks the response against the hash.
    script.integrity = integrity;
    script.crossOrigin = 'anonymous';
    script.src = src;
    script.async = true;

    script.onerror = () => {
        // Error occurred while loading script
        console.error('Error occurred while loading script', src);
    };

    document.body.appendChild(script);

    return script;
}

// Add a <link> to the <head> element
function hljs_addStylesheet(src, title, disabled, integrity) {
    const stylesheet = document.createElement('link');
    stylesheet.rel = 'stylesheet';
    stylesheet.integrity = integrity;
    stylesheet.crossOrigin = 'anonymous';
    stylesheet.href = src;
    if (title) stylesheet.title = title;
    if (disabled) stylesheet.disabled = disabled;

    stylesheet.onerror = () => {
        // Error occurred while loading stylesheet
        console.error('Error occurred while loading stylesheet', src);
    };

    document.head.appendChild(stylesheet);

    return stylesheet;
}

function hljs_addInlineStylesheet(code) {
    const stylesheet = document.createElement('style');
    stylesheet.innerText = code;

    document.head.appendChild(stylesheet);

    return stylesheet;
}