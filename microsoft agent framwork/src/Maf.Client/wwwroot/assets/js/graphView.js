// واسطِ Cytoscape.js برای صفحهٔ گرافِ دانش. از طریقِ IJSRuntime صدا زده می‌شود.
// یک نمونهٔ cytoscape به‌ازای هر container نگه می‌دارد.
window.mafGraph = (function () {
    const instances = {};
    const states = {};
    const GRAY = "#d2d7de";
    let miniInstance = null;
    let pulseTimer = null;

    function stopPulse(cy) {
        if (pulseTimer) {
            clearInterval(pulseTimer);
            pulseTimer = null;
        }
        if (cy) {
            cy.nodes().stop(true, false);
        }
    }

    // یک هالهٔ تپنده (glow) روی گره‌های هدف با overlay ایجاد می‌کند.
    function startPulse(cy, targets) {
        stopPulse(cy);
        if (!targets || targets.length === 0) {
            return;
        }
        let grow = true;
        pulseTimer = setInterval(function () {
            targets.animate(
                { style: { "overlay-padding": grow ? 12 : 4, "overlay-opacity": grow ? 0.45 : 0.22 } },
                { duration: 600 });
            grow = !grow;
        }, 650);
    }

    // اندازهٔ گره بر اساسِ درجه (تعداد یال‌های متصل): گره‌های پرارتباط‌تر بزرگ‌تر.
    function nodeSize(ele) {
        const degree = ele.degree(false);
        return Math.min(52, 14 + 6 * Math.sqrt(degree));
    }

    const baseStyle = [
        {
            selector: "node",
            style: {
                "background-color": "data(color)",
                "label": "data(label)",
                "font-size": 7,
                "width": nodeSize,
                "height": nodeSize,
                "color": "#2f3b52",
                "text-valign": "center",
                "text-halign": "center",
                "text-max-width": 70,
                "text-wrap": "ellipsis",
                "min-zoomed-font-size": 6
            }
        },
        {
            selector: "edge",
            style: {
                "width": 1.5,
                "line-color": "#9aa3b2",
                "curve-style": "bezier",
                "target-arrow-shape": "triangle",
                "target-arrow-color": "#9aa3b2",
                "arrow-scale": 0.7,
                "opacity": 0.8
            }
        },
        {
            selector: "node:selected",
            style: { "border-width": 3, "border-color": "#2f6df0" }
        },
        {
            selector: "edge:selected",
            style: { "line-color": "#2f6df0", "target-arrow-color": "#2f6df0", "width": 2.5 }
        }
    ];

    function layoutOptions(name) {
        const common = { animate: false, fit: true, padding: 30 };
        switch (name) {
            case "concentric":
                return { name: "concentric", ...common, minNodeSpacing: 20 };
            case "grid":
                return { name: "grid", ...common };
            case "circle":
                return { name: "circle", ...common };
            case "breadthfirst":
                return { name: "breadthfirst", ...common, spacingFactor: 1.1 };
            default:
                return { name: "cose", ...common, nodeRepulsion: 6000, idealEdgeLength: 70 };
        }
    }

    // رنگِ هر گره را بر اساسِ حالتِ رنگ‌بندی و مجموعهٔ گروه‌های غیرفعال (خاکستری) محاسبه می‌کند.
    function recolor(containerId) {
        const cy = instances[containerId];
        const state = states[containerId];
        if (!cy || !state) {
            return;
        }

        const colorKey = state.mode === "type" ? "typeColor" : "commColor";
        const groupKey = state.mode === "type" ? "type" : "community";
        cy.batch(function () {
            cy.nodes().forEach(function (n) {
                const inactive = state.inactive.has(n.data(groupKey));
                n.data("color", inactive ? GRAY : n.data(colorKey));
            });
        });
    }

    return {
        render: function (containerId, nodes, edges, colorMode, layout, dotNetRef) {
            const container = document.getElementById(containerId);
            if (!container || typeof cytoscape === "undefined") {
                return;
            }

            stopPulse(instances[containerId]);
            if (instances[containerId]) {
                instances[containerId].destroy();
                delete instances[containerId];
            }

            const colorKey = colorMode === "type" ? "typeColor" : "commColor";
            const elements = [];
            nodes.forEach(function (n) {
                elements.push({
                    data: {
                        id: n.id,
                        label: n.label,
                        community: n.community,
                        type: n.type,
                        commColor: n.commColor,
                        typeColor: n.typeColor,
                        color: n[colorKey]
                    }
                });
            });
            edges.forEach(function (e) {
                elements.push({
                    data: { id: e.id, source: e.source, target: e.target, label: e.label }
                });
            });

            const cy = cytoscape({
                container: container,
                elements: elements,
                style: baseStyle,
                layout: layoutOptions(layout),
                wheelSensitivity: 0.2
            });

            if (dotNetRef) {
                cy.on("tap", "node", function (event) {
                    dotNetRef.invokeMethodAsync("OnNodeTapped", event.target.id());
                });
                cy.on("tap", "edge", function (event) {
                    dotNetRef.invokeMethodAsync("OnEdgeTapped", event.target.id());
                });
            }

            instances[containerId] = cy;
            states[containerId] = { mode: colorMode, inactive: new Set() };
        },

        // گره‌های داده‌شده را با glowِ تپنده پررنگ و بقیه را کم‌رنگ می‌کند (نتیجهٔ جست‌وجو).
        highlight: function (containerId, ids) {
            const cy = instances[containerId];
            if (!cy) {
                return;
            }
            // glow قبلی را کامل پاک می‌کند تا جست‌وجوی جدید روی بقایای قبلی ننشیند.
            this.clearHighlight(containerId);
            const set = new Set((ids || []).map(function (id) { return String(id).toLowerCase(); }));
            cy.batch(function () {
                cy.nodes().forEach(function (n) {
                    const on = set.has(String(n.id()).toLowerCase());
                    n.style("opacity", on ? 1 : 0.12);
                    n.style("text-opacity", on ? 1 : 0.08);
                    if (on) {
                        n.style({ "overlay-color": "#ffb300", "overlay-opacity": 0.3, "overlay-padding": 6 });
                    } else {
                        n.removeStyle("overlay-color overlay-opacity overlay-padding");
                    }
                });
                cy.edges().forEach(function (e) {
                    const on = set.has(String(e.source().id()).toLowerCase())
                        && set.has(String(e.target().id()).toLowerCase());
                    e.style("opacity", on ? 0.9 : 0.05);
                });
            });
            startPulse(cy, cy.nodes().filter(function (n) {
                return set.has(String(n.id()).toLowerCase());
            }));
        },

        // همهٔ گره‌ها/یال‌ها را به حالتِ عادی برمی‌گرداند و glow را متوقف می‌کند.
        clearHighlight: function (containerId) {
            const cy = instances[containerId];
            if (!cy) {
                return;
            }
            stopPulse(cy);
            cy.batch(function () {
                cy.nodes().removeStyle("opacity text-opacity overlay-color overlay-opacity overlay-padding");
                cy.edges().removeStyle("opacity");
            });
            recolor(containerId);
        },

        setColorMode: function (containerId, mode) {
            const state = states[containerId];
            if (state) {
                state.mode = mode;
                state.inactive = new Set();
                recolor(containerId);
            }
        },

        // کلیدهای گروهِ غیرفعال (تیک‌نخورده) را خاکستری می‌کند؛ بقیه رنگِ خودشان.
        setInactiveGroups: function (containerId, keys) {
            const state = states[containerId];
            if (state) {
                state.inactive = new Set(keys || []);
                recolor(containerId);
            }
        },

        setLayout: function (containerId, layout) {
            const cy = instances[containerId];
            if (cy) {
                cy.layout(layoutOptions(layout)).run();
            }
        },

        fit: function (containerId) {
            const cy = instances[containerId];
            if (cy) {
                cy.fit(undefined, 30);
            }
        },

        destroy: function (containerId) {
            stopPulse(instances[containerId]);
            const cy = instances[containerId];
            if (cy) {
                cy.destroy();
                delete instances[containerId];
                delete states[containerId];
            }
        },

        // یک مینی‌گرافِ «مبدأ —[رابطه]→ مقصد» برای پنلِ جزئیاتِ یال.
        renderMini: function (containerId, data) {
            const container = document.getElementById(containerId);
            if (!container || typeof cytoscape === "undefined") {
                return;
            }
            if (miniInstance) {
                miniInstance.destroy();
                miniInstance = null;
            }

            miniInstance = cytoscape({
                container: container,
                elements: [
                    { data: { id: "s", label: data.sourceLabel, color: data.sourceColor }, position: { x: 70, y: 100 } },
                    { data: { id: "t", label: data.targetLabel, color: data.targetColor }, position: { x: 250, y: 100 } },
                    { data: { id: "e", source: "s", target: "t", label: data.type } }
                ],
                style: [
                    {
                        selector: "node",
                        style: {
                            "background-color": "data(color)",
                            "label": "data(label)",
                            "font-size": 12,
                            "font-weight": "bold",
                            "width": 40,
                            "height": 40,
                            "color": "#2f3b52",
                            "text-valign": "bottom",
                            "text-halign": "center",
                            "text-margin-y": 5,
                            "text-max-width": 130,
                            "text-wrap": "wrap"
                        }
                    },
                    {
                        selector: "edge",
                        style: {
                            "width": 3,
                            "line-color": "#8a97b0",
                            "curve-style": "bezier",
                            "target-arrow-shape": "triangle",
                            "target-arrow-color": "#8a97b0",
                            "arrow-scale": 1.2,
                            "label": "data(label)",
                            "font-size": 11,
                            "color": "#2f3b52",
                            "text-background-color": "#ffffff",
                            "text-background-opacity": 1,
                            "text-background-padding": 3,
                            "text-rotation": "autorotate"
                        }
                    }
                ],
                layout: { name: "preset", fit: true, padding: 36 },
                userZoomingEnabled: false,
                userPanningEnabled: false,
                autoungrabify: true,
                boxSelectionEnabled: false
            });
        },

        destroyMini: function () {
            if (miniInstance) {
                miniInstance.destroy();
                miniInstance = null;
            }
        }
    };
})();
