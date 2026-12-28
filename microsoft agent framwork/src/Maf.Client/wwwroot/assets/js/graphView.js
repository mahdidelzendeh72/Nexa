// واسطِ Cytoscape.js برای صفحهٔ گرافِ دانش. از طریقِ IJSRuntime صدا زده می‌شود.
// یک نمونهٔ cytoscape به‌ازای هر container نگه می‌دارد.
window.mafGraph = (function () {
    const instances = {};

    const baseStyle = [
        {
            selector: "node",
            style: {
                "background-color": "data(color)",
                "label": "data(label)",
                "font-size": 7,
                "width": 18,
                "height": 18,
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

    function applyColor(cy, mode) {
        const key = mode === "type" ? "typeColor" : "commColor";
        cy.batch(function () {
            cy.nodes().forEach(function (n) {
                n.data("color", n.data(key));
            });
        });
    }

    return {
        render: function (containerId, nodes, edges, colorMode, layout) {
            const container = document.getElementById(containerId);
            if (!container || typeof cytoscape === "undefined") {
                return;
            }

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
            instances[containerId] = cy;
        },

        setColorMode: function (containerId, mode) {
            const cy = instances[containerId];
            if (cy) {
                applyColor(cy, mode);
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
            const cy = instances[containerId];
            if (cy) {
                cy.destroy();
                delete instances[containerId];
            }
        }
    };
})();
