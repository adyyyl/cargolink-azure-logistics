/* CargoLink v3.1 — Refined Motion Choreography (GSAP + ScrollTrigger), Spotlight & Controls */
(function () {
    "use strict";

    var reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    var root = document.documentElement;

    function applyTheme(t) {
        if (t === "dark") root.setAttribute("data-theme", "dark");
        else root.removeAttribute("data-theme");
        document.querySelectorAll("[data-theme-icon]").forEach(function (el) {
            el.className = t === "dark" ? "bi bi-sun-fill text-warning" : "bi bi-moon-stars";
        });
        window.dispatchEvent(new CustomEvent("cargolink:themechange", { detail: { theme: t } }));
    }

    var savedTheme = "light";
    try { savedTheme = localStorage.getItem("cargolink_theme") || "light"; } catch (e) { }
    if (!document.body || !document.body.classList.contains("cl-public")) {
        applyTheme(savedTheme);
    }

    window.toggleCargoLinkTheme = function () {
        savedTheme = root.getAttribute("data-theme") === "dark" ? "light" : "dark";
        try { localStorage.setItem("cargolink_theme", savedTheme); } catch (e) { }
        applyTheme(savedTheme);
    };

    window.toggleCargoLinkSidebar = function (forceClose) {
        var sb = document.getElementById("clSidebar");
        var bd = document.getElementById("clSidebarBackdrop");
        if (!sb) return;
        var shouldOpen = forceClose === true ? false : !sb.classList.contains("open");
        sb.classList.toggle("open", shouldOpen);
        if (bd) bd.classList.toggle("show", shouldOpen);
    };

    document.addEventListener("DOMContentLoaded", function () {
        if (!document.body.classList.contains("cl-public")) applyTheme(savedTheme);

        // Sticky Public Nav + Scroll Progress Hairline Rail
        var pubNav = document.querySelector(".cl-pub-nav");
        var rail = document.getElementById("clScrollProgress");
        if (pubNav || rail) {
            var onScroll = function () {
                if (pubNav) pubNav.classList.toggle("scrolled", window.scrollY > 36);
                if (rail) {
                    var max = document.documentElement.scrollHeight - window.innerHeight;
                    var pct = max > 0 ? Math.min(100, (window.scrollY / max) * 100) : 0;
                    rail.style.width = pct.toFixed(1) + "%";
                }
            };
            window.addEventListener("scroll", onScroll, { passive: true });
            onScroll();
        }

        // Subtle pointer radial spotlight on .cl-spotlight surfaces (CSS vars only)
        if (!reducedMotion) {
            document.querySelectorAll(".cl-spotlight").forEach(function (card) {
                card.addEventListener("mousemove", function (ev) {
                    var r = card.getBoundingClientRect();
                    card.style.setProperty("--mx", ((ev.clientX - r.left) / r.width * 100).toFixed(1) + "%");
                    card.style.setProperty("--my", ((ev.clientY - r.top) / r.height * 100).toFixed(1) + "%");
                }, { passive: true });
            });
        }

        // Animated KPI Count-Up (triggers once visible for scroll counters)
        function animateCounter(el) {
            if (el.getAttribute("data-counted") === "1") return;
            el.setAttribute("data-counted", "1");
            var target = parseFloat(el.getAttribute("data-count-to"));
            if (isNaN(target)) return;
            var dec = parseInt(el.getAttribute("data-decimals") || "0", 10);
            var suffix = el.getAttribute("data-suffix") || "";
            if (reducedMotion) {
                el.textContent = (dec > 0 ? target.toFixed(dec) : Math.round(target)) + suffix;
                return;
            }
            var start = performance.now();
            var dur = 900;
            function step(now) {
                var p = Math.min(1, (now - start) / dur);
                var eased = 1 - Math.pow(1 - p, 4);
                var v = target * eased;
                el.textContent = (dec > 0 ? v.toFixed(dec) : Math.round(v)) + suffix;
                if (p < 1) requestAnimationFrame(step);
                else el.textContent = (dec > 0 ? target.toFixed(dec) : Math.round(target)) + suffix;
            }
            requestAnimationFrame(step);
        }

        var counters = document.querySelectorAll("[data-count-to]");
        if ("IntersectionObserver" in window && counters.length > 0) {
            var cio = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    if (entry.isIntersecting) {
                        animateCounter(entry.target);
                        cio.unobserve(entry.target);
                    }
                });
            }, { threshold: 0.25 });
            counters.forEach(function (c) { cio.observe(c); });
        } else {
            counters.forEach(animateCounter);
        }

        // Cohesive GSAP + ScrollTrigger Motion Language (expo-out precision curve)
        if (!reducedMotion && window.gsap) {
            if (window.ScrollTrigger) window.gsap.registerPlugin(window.ScrollTrigger);

            if (document.querySelector(".gsap-hero")) {
                window.gsap.fromTo(".gsap-hero",
                    { y: 26, opacity: 0 },
                    { y: 0, opacity: 1, duration: 0.85, stagger: 0.08, ease: "expo.out", clearProps: "transform,opacity" }
                );
            }
            if (document.querySelector(".gsap-float")) {
                window.gsap.to(".gsap-float", {
                    y: -8, duration: 3.6, repeat: -1, yoyo: true, ease: "sine.inOut", stagger: 0.4
                });
            }
            if (document.querySelector(".gsap-card")) {
                window.gsap.fromTo(".gsap-card",
                    { y: 14, opacity: 0 },
                    { y: 0, opacity: 1, duration: 0.52, stagger: 0.045, ease: "power3.out", clearProps: "transform,opacity" }
                );
            }

            if (window.ScrollTrigger) {
                var reveal = function (sel, fromVars) {
                    document.querySelectorAll(sel).forEach(function (el) {
                        window.gsap.fromTo(el, fromVars, {
                            x: 0, y: 0, scale: 1, opacity: 1,
                            duration: 0.78, ease: "expo.out", clearProps: "transform,opacity",
                            scrollTrigger: { trigger: el, start: "top 86%", once: true }
                        });
                    });
                };
                reveal(".gsap-reveal-up", { y: 34, opacity: 0 });
                reveal(".gsap-reveal-left", { x: -34, opacity: 0 });
                reveal(".gsap-reveal-right", { x: 34, opacity: 0 });
                reveal(".gsap-reveal-scale", { scale: 0.96, y: 18, opacity: 0 });

                document.querySelectorAll(".gsap-stagger-group").forEach(function (group) {
                    var kids = group.querySelectorAll(".gsap-stagger-item");
                    if (!kids.length) return;
                    window.gsap.fromTo(kids, { y: 20, opacity: 0 }, {
                        y: 0, opacity: 1, duration: 0.62, stagger: 0.07, ease: "power3.out", clearProps: "transform,opacity",
                        scrollTrigger: { trigger: group, start: "top 85%", once: true }
                    });
                });

                document.querySelectorAll(".gsap-parallax").forEach(function (el) {
                    window.gsap.to(el, {
                        y: -28, ease: "none",
                        scrollTrigger: { trigger: el, start: "top bottom", end: "bottom top", scrub: 0.8 }
                    });
                });
            }
        }

        // Offline Code-39 SVG Barcode Generator
        document.querySelectorAll("[data-barcode]").forEach(function (node) {
            renderCode39(node, node.getAttribute("data-barcode") || "");
        });

        // Auto-dismiss alerts
        document.querySelectorAll(".cl-auto-dismiss").forEach(function (a) {
            setTimeout(function () {
                if (window.bootstrap && window.bootstrap.Alert) {
                    try { window.bootstrap.Alert.getOrCreateInstance(a).close(); } catch (e) { }
                }
            }, 5200);
        });
    });

    // Copy buttons with feedback
    document.addEventListener("click", function (ev) {
        var btn = ev.target.closest("[data-copy-text]");
        if (!btn) return;
        var txt = btn.getAttribute("data-copy-text");
        var done = function () {
            var orig = btn.innerHTML;
            btn.innerHTML = '<i class="bi bi-check2 text-success"></i>';
            setTimeout(function () { btn.innerHTML = orig; }, 1400);
        };
        if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(txt).then(done).catch(done);
        } else {
            var ta = document.createElement("textarea");
            ta.value = txt; document.body.appendChild(ta); ta.select();
            try { document.execCommand("copy"); } catch (e) { }
            document.body.removeChild(ta); done();
        }
    });

    // Quick-fill demo role buttons
    document.addEventListener("click", function (ev) {
        var fill = ev.target.closest("[data-fill-email]");
        if (!fill) return;
        var em = document.getElementById("LoginEmail");
        var pw = document.getElementById("LoginPassword");
        if (em && pw) {
            em.value = fill.getAttribute("data-fill-email");
            pw.value = fill.getAttribute("data-fill-pass");
            em.focus();
        }
    });

    // Keyboard shortcut "/" focuses topbar global search
    document.addEventListener("keydown", function (ev) {
        if (ev.key === "/" && !/INPUT|TEXTAREA|SELECT/.test(document.activeElement.tagName)) {
            var gs = document.getElementById("clGlobalSearch");
            if (gs) { ev.preventDefault(); gs.focus(); }
        }
    });

    function renderCode39(container, raw) {
        var map = {
            "0":"nnnwwnwnn","1":"wnnwnnnnw","2":"nnwwnnnnw","3":"wnwwnnnnn","4":"nnnwwnnnw","5":"wnnwwnnnn",
            "6":"nnwwwnnnn","7":"nnnwnnwnw","8":"wnnwnnwnn","9":"nnwwnnwnn","A":"wnnnnwnnw","B":"nnwnnwnnw",
            "C":"wnwnnwnnn","D":"nnnnwwnnw","E":"wnnnwwnnn","F":"nnwnwwnnn","G":"nnnnnwwnw","H":"wnnnnwwnn",
            "I":"nnwnnwwnn","J":"nnnnwwwnn","K":"wnnnnnnww","L":"nnwnnnnww","M":"wnwnnnnwn","N":"nnnnwnnww",
            "O":"wnnnwnnwn","P":"nnwnwnnwn","Q":"nnnnnnwww","R":"wnnnnnwwn","S":"nnwnnnwwn","T":"nnnnwnwwn",
            "U":"wwnnnnnnw","V":"nwwnnnnnw","W":"wwwnnnnnn","X":"nwnnwnnnw","Y":"wwnnwnnnn","Z":"nwwnwnnnn",
            "-":"nwnnnnwnw","*":"nwnnwnwnn"," ":"nwwnnnwnn"
        };
        var text = "*" + raw.toUpperCase().replace(/[^0-9A-Z\- ]/g, "") + "*";
        var x = 8, rects = [];
        for (var i = 0; i < text.length; i++) {
            var pat = map[text[i]] || map[" "];
            for (var j = 0; j < pat.length; j++) {
                var w = pat[j] === "w" ? 4 : 2;
                if (j % 2 === 0) rects.push('<rect x="' + x + '" y="4" width="' + w + '" height="54" fill="#0f172a"/>');
                x += w;
            }
            x += 2;
        }
        var total = x + 8;
        container.innerHTML = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + total + ' 62" style="width:100%;max-width:340px;height:62px;"><rect width="' + total + '" height="62" fill="#fff"/>' + rects.join("") + '</svg>';
    }
})();
