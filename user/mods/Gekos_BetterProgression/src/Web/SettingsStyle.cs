namespace GekosBetterProgression.Web;

public static class SettingsStyle
{
    public const string Css = """
        html, body { margin: 0; background: #14161a; }
        .gk { --bg:#14161a; --panel:#1b1e24; --raised:#242830; --line:#31363f; --text:#e4e6ea; --dim:#9aa1ac; --accent:#d8b765; --mine:#6fb3e8; --good:#7cc48a; --bad:#e58a7a; --vibe:#b79be8; --preset:#5cc2ae;
              color:var(--text); background:var(--bg); font:14px/1.45 system-ui, "Segoe UI", Roboto, sans-serif; min-height:100vh; }
        .gk * { box-sizing:border-box; }
        .gk h1 { font-size:17px; font-weight:600; margin:0; }
        .gk h2 { font-size:20px; font-weight:600; margin:0 0 4px; }
        .gk h3 { font-size:14px; font-weight:600; margin:0; }
        .gk button { font:inherit; color:var(--text); background:var(--raised); border:1px solid var(--line); border-radius:6px; padding:5px 12px; cursor:pointer; }
        .gk button:hover:not(:disabled) { border-color:var(--dim); }
        .gk button:disabled { opacity:.45; cursor:default; }
        .gk button.primary { background:var(--accent); border-color:var(--accent); color:#1a1710; font-weight:600; }
        .gk button.quiet { background:none; border-color:transparent; color:var(--dim); padding:3px 7px; }
        .gk button.quiet:hover { color:var(--text); background:var(--raised); }
        .gk input, .gk select { font:inherit; color:var(--text); background:#101216; border:1px solid var(--line); border-radius:6px; padding:5px 8px; min-width:0; }
        .gk input[type=number] { width:92px; }
        .gk input[type=checkbox] { appearance:none; flex:none; width:36px; height:20px; padding:0; border-radius:10px; background:#3a404a; border:none; position:relative; cursor:pointer; margin:0; }
        .gk input[type=checkbox]::after { content:""; position:absolute; top:3px; left:3px; width:14px; height:14px; border-radius:50%; background:#c9ced6; transition:left .12s; }
        .gk input[type=checkbox]:checked { background:var(--accent); }
        .gk input[type=checkbox]:checked::after { left:19px; background:#1a1710; }
        .gk :focus-visible { outline:2px solid var(--accent); outline-offset:2px; }
        .gk .dim { color:var(--dim); }
        .gk .grow { flex:1; }

        .gk .top { position:sticky; top:0; z-index:40; display:flex; align-items:center; gap:10px; padding:10px 20px; background:var(--panel); border-bottom:1px solid var(--line); }
        .gk .top a { color:var(--dim); text-decoration:none; }
        .gk .top a:hover { color:var(--text); }
        .gk .vibe-switch { display:flex; align-items:center; gap:9px; padding:5px 10px 5px 14px; margin-right:8px; border:1px solid var(--vibe); border-radius:18px; color:var(--vibe); font-weight:600; cursor:pointer; }
        .gk .vibe-switch.on { background:#b79be82e; color:#dccdf7; box-shadow:0 0 14px #b79be840; }
        .gk .vibe-switch input:checked { background:var(--vibe); }
        .gk .vibe-switch .tip { border-color:currentColor; color:inherit; font-weight:400; }
        .gk .body { display:grid; grid-template-columns:246px minmax(0,1fr); }
        .gk nav { position:sticky; top:55px; align-self:start; height:calc(100vh - 55px); overflow:auto; padding:14px 10px; border-right:1px solid var(--line); }
        .gk nav input { width:100%; margin-bottom:10px; }
        .gk nav button { display:flex; align-items:center; gap:9px; justify-content:flex-start; width:100%; text-align:left; background:none; border:none; padding:5px 10px; color:var(--dim); }
        .gk nav button.on { background:var(--raised); color:var(--text); }
        .gk h4 { margin:14px 10px 5px; font-size:12px; font-weight:600; color:var(--dim); }
        .gk nav h4.major { margin-top:16px; padding-top:14px; border-top:1px solid var(--line); color:var(--accent); font-size:13px; }
        .gk .dot { flex:none; width:8px; height:8px; border-radius:50%; border:1px solid var(--dim); }
        .gk .dot.on { background:var(--good); border-color:var(--good); }
        .gk .dot.none { border-color:transparent; }
        .gk .count { margin-left:auto; font-size:12px; color:var(--mine); }
        .gk main { padding:22px 26px 80px; min-width:0; }
        .gk .lead { color:var(--dim); max-width:85ch; margin:0 0 16px; white-space:pre-line; }
        .gk .title { display:flex; align-items:center; gap:14px; margin-bottom:4px; }
        .gk .title h2 { margin:0; }
        .gk .notice { border:1px solid var(--line); border-left:3px solid var(--accent); background:var(--panel); border-radius:6px; padding:9px 13px; margin-bottom:12px; max-width:1100px; }
        .gk .notice.bad { border-left-color:var(--bad); }
        .gk .notice ul { margin:8px 0; padding-left:20px; }
        .gk .link { background:none; border:none; padding:0; color:var(--accent); text-align:left; }
        .gk .link:hover { text-decoration:underline; }

        .gk .switch { display:inline-flex; align-items:center; gap:8px; padding:4px 6px 4px 12px; border:1px solid var(--line); border-radius:16px; color:var(--dim); font-weight:600; cursor:pointer; }
        .gk .switch.on { border-color:var(--good); color:var(--good); }
        .gk .switch input:checked { background:var(--good); }
        .gk .off > .group, .gk .off > .containers, .gk header + .off { opacity:.5; }

        .gk .group { border:1px solid var(--line); border-radius:8px; background:var(--panel); margin:0 0 14px; max-width:1100px; }
        .gk .group > header { display:flex; align-items:center; gap:8px; padding:9px 14px; border-bottom:1px solid var(--line); flex-wrap:wrap; }
        .gk .group .group { margin:12px 14px; background:#181b20; }
        .gk .row { display:grid; grid-template-columns:minmax(170px,280px) minmax(0,1fr) auto; gap:14px; align-items:center; padding:8px 14px; border-top:1px solid #23272e; }
        .gk .row:first-child { border-top:none; }
        .gk .row.tall { align-items:start; }
        .gk .label { display:flex; align-items:center; gap:7px; }
        .gk .from { display:flex; align-items:center; justify-content:flex-end; min-width:62px; }
        .gk .origin { flex:none; padding:1px 8px; border-radius:9px; font-size:12px; color:#777e89; border:1px solid transparent; max-width:140px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .origin.preset { color:var(--preset); border-color:var(--preset); }
        .gk .origin.user { color:var(--mine); border-color:var(--mine); background:#6fb3e81f; }

        .gk .tip { position:relative; flex:none; width:16px; height:16px; border-radius:50%; border:1px solid var(--dim); color:var(--dim); font-size:11px; line-height:14px; text-align:center; cursor:help; }
        .gk .tip.vibe { width:auto; border-radius:8px; padding:0 6px; border-color:var(--vibe); color:var(--vibe); white-space:nowrap; }
        .gk .tip > span { display:none; position:absolute; z-index:30; left:50%; top:22px; transform:translateX(-30%); width:max-content; max-width:430px; padding:9px 12px; background:#2b3039; border:1px solid #454c58; border-radius:6px; color:var(--text); font-size:13px; font-weight:400; line-height:1.45; text-align:left; white-space:pre-line; box-shadow:0 6px 20px #0008; }
        .gk .top .tip > span { transform:translateX(-85%); }
        .gk .tip:hover > span, .gk .tip:focus > span { display:block; }
        .gk .tip code { display:block; margin-top:6px; color:var(--dim); font-size:12px; }

        .gk .values { display:flex; flex-wrap:wrap; align-items:center; gap:7px; }
        .gk .pair { display:inline-flex; align-items:center; gap:7px; }
        .gk .pair input[type=number] { width:76px; }
        .gk .fixed { display:flex; flex-wrap:wrap; gap:14px; }
        .gk .fixed label { display:grid; gap:3px; }
        .gk .fixed input[type=number] { width:76px; }
        .gk .chip { display:inline-flex; align-items:center; gap:4px; padding:2px 4px 2px 10px; background:var(--raised); border:1px solid var(--line); border-radius:14px; }
        .gk .chip:has(.missing) { border-color:var(--bad); }
        .gk .chip button, .gk .x { background:none; border:none; padding:0 6px; color:var(--dim); }
        .gk .chip button:hover, .gk .x:hover { color:var(--bad); }
        .gk .missing { color:#ff8f7d; text-decoration:underline wavy #ff8f7d99; text-underline-offset:3px; }
        .gk input.missing { border-color:#ff6b57; background:#ff6b5722; text-decoration:none; }
        .gk .absent { color:var(--dim); font-style:italic; }
        .gk .add { color:var(--dim); border-style:dashed; margin-top:4px; }
        .gk button.danger { border-color:var(--bad); color:var(--bad); }
        .gk table { border-collapse:collapse; }
        .gk th { font-weight:400; font-size:12px; color:var(--dim); text-align:left; padding:0 14px 3px 0; }
        .gk td { padding:3px 14px 3px 0; }
        .gk .dictionary { display:grid; gap:4px; }
        .gk .dictionary h4 { margin:10px 0 2px; }
        .gk .entry { display:flex; align-items:center; gap:10px; padding:4px 6px 4px 10px; background:#15181c; border:1px solid #262b32; border-left:3px solid #262b32; border-radius:6px; }
        .gk .entry.preset { border-left-color:var(--preset); }
        .gk .entry.user { border-left-color:var(--mine); }
        .gk .entry .key { min-width:0; flex:1 1 150px; overflow-wrap:anywhere; }
        .gk .entry .values { flex:2 1 240px; }

        .gk .picker { position:relative; display:inline-block; }
        .gk .picker input { width:210px; }
        .gk .picker ul { position:absolute; z-index:35; top:34px; left:0; width:400px; max-width:80vw; max-height:320px; overflow:auto; margin:0; padding:4px; list-style:none; background:#2b3039; border:1px solid #454c58; border-radius:6px; box-shadow:0 6px 20px #0008; }
        .gk .picker li button { width:100%; text-align:left; background:none; border:none; display:flex; justify-content:space-between; gap:10px; }
        .gk .picker li button:hover, .gk .picker li button.on { background:#39404b; }
        .gk .picker li .dim { font-size:12px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .picker .none { padding:5px 12px; color:#ff8f7d; }

        .gk .button { display:inline-block; font:inherit; color:var(--text); background:var(--raised); border:1px solid var(--line); border-radius:6px; padding:5px 12px; cursor:pointer; text-decoration:none; }
        .gk .button:hover { border-color:var(--dim); }
        .gk .button input[type=file] { position:absolute; width:1px; height:1px; opacity:0; padding:0; }
        .gk .stack .notice { margin:10px 14px; }
        .gk .stack .hint { margin:9px 14px; }
        .gk .create { display:flex; flex-wrap:wrap; align-items:center; gap:10px 16px; padding:12px 14px; background:#15181c; border-bottom:1px solid var(--line); }
        .gk .create label { display:inline-flex; align-items:center; gap:8px; }
        .gk .create .wide { width:380px; max-width:60vw; }
        .gk .layer { display:flex; gap:12px; align-items:center; padding:9px 14px; border-top:1px solid #23272e; }
        .gk .layer p { margin:1px 0 0; color:var(--dim); white-space:pre-line; }
        .gk .layer.yours { background:#6fb3e812; }
        .gk .layer.active { background:#5cc2ae12; user-select:none; }
        .gk .layer.dragged { opacity:.45; }
        .gk .layer.above { box-shadow:0 -3px 0 -1px var(--accent); }
        .gk .layer.below { box-shadow:0 3px 0 -1px var(--accent); }
        .gk .handle { cursor:grab; color:var(--dim); font-size:18px; padding:4px 6px; touch-action:none; }
        .gk .handle:active { cursor:grabbing; }

        .gk .modules { display:grid; grid-template-columns:repeat(auto-fill,minmax(290px,1fr)); gap:10px; max-width:1100px; margin-top:10px; }
        .gk .modules article { padding:10px 12px; background:var(--panel); border:1px solid var(--line); border-radius:8px; }
        .gk .modules article.off p, .gk .modules article.off .link { opacity:.55; }
        .gk .modules header { display:flex; justify-content:space-between; align-items:center; }
        .gk .modules .link { color:var(--text); font-weight:600; }
        .gk .modules p { margin:6px 0 0; color:var(--dim); font-size:13px; }

        .gk .containers { display:grid; grid-template-columns:repeat(auto-fill,minmax(310px,1fr)); gap:12px; }
        .gk .container { display:flex; flex-direction:column; gap:8px; padding:12px 14px; background:var(--panel); border:1px solid var(--line); border-radius:8px; }
        .gk .container.starter { border-color:var(--accent); }
        .gk .container p { margin:0; }
        .gk .container > header, .gk .container footer { display:flex; align-items:center; gap:8px; justify-content:space-between; }
        .gk .container footer { margin-top:auto; }
        .gk .container header label { display:inline-flex; gap:6px; align-items:center; color:var(--dim); cursor:pointer; }
        .gk .container input[type=radio] { accent-color:var(--accent); }
        .gk .better { color:var(--good); } .gk .worse { color:var(--bad); }
        .gk .grids { display:flex; flex-wrap:wrap; gap:16px; align-items:flex-start; }
        .gk .cells { display:grid; border:1px solid #59616e; background:#0d0f12; margin-bottom:8px; }
        .gk .cells i { aspect-ratio:1; border:1px solid #2b3038; }
        .gk .entry .grids { flex:0 0 auto; }
        .gk .entry .grid { display:flex; align-items:center; gap:12px; }
        .gk .entry .cells { order:3; margin:0; }
        .gk .entry .step { margin:0; } .gk .entry .step .dim { width:auto; }
        .gk .containers + p { margin:12px 0; }
        .gk .row > .value { display:flex; align-items:center; min-width:0; }
        .gk .row > .value > div { flex:1 1 auto; min-width:0; }
        .gk .step { display:flex; align-items:center; gap:3px; margin-top:4px; }
        .gk .step .dim { width:44px; font-size:12px; }
        .gk .step button { padding:2px 8px; }
        .gk .step input[type=number] { width:38px; padding:3px 2px; text-align:center; appearance:textfield; }

        .gk .sides { display:none; gap:5px; margin-bottom:12px; }
        .gk .sides .on { border-color:var(--accent); color:var(--accent); }
        .gk .split { display:grid; grid-template-columns:minmax(0,1fr) minmax(0,1fr); gap:22px; }
        .gk .split > .side { position:sticky; top:68px; align-self:start; max-height:calc(100vh - 82px); overflow:auto; }
        .gk .split > .side > p { margin:3px 0 10px; }
        .gk .split .row { grid-template-columns:minmax(120px,190px) minmax(0,1fr) auto; }
        @media (max-width:1450px) { .gk .sides { display:flex; } .gk .split { grid-template-columns:minmax(0,1fr); } .gk .split > .side { display:none; position:static; max-height:none; } .gk .split.previewing > .side { display:block; } .gk .split.previewing > .settings { display:none; } }
        .gk .tools { display:flex; flex-wrap:wrap; gap:8px 12px; align-items:center; margin-bottom:12px; }
        .gk .tools label { display:inline-flex; align-items:center; gap:7px; color:var(--dim); }
        .gk .tabs { display:flex; flex-wrap:wrap; gap:5px; margin-bottom:12px; }
        .gk .tabs button.on { border-color:var(--accent); color:var(--accent); }
        .gk .tabs small { margin-left:5px; color:var(--mine); }
        .gk .levels { display:grid; grid-template-columns:repeat(auto-fit,minmax(200px,1fr)); gap:10px; align-items:start; }
        .gk .level { background:var(--panel); border:1px solid var(--line); border-radius:8px; padding:9px; min-width:0; }
        .gk .level h3 { display:flex; justify-content:space-between; padding:0 3px 7px; }
        .gk .offer { padding:5px 7px; border-radius:5px; border-left:3px solid transparent; }
        .gk .offer:hover { background:var(--raised); }
        .gk .offer.up { border-left-color:var(--bad); background:#e58a7a14; }
        .gk .offer.down { border-left-color:var(--good); background:#7cc48a14; }
        .gk .offer .line { display:flex; gap:6px; align-items:baseline; }
        .gk .offer .line b { font-weight:500; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .offer .move { margin-left:auto; font-size:12px; white-space:nowrap; }
        .gk .offer.up .move { color:var(--bad); } .gk .offer.down .move { color:var(--good); }
        .gk .offer small { display:block; color:var(--dim); font-size:12px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .tag { font-size:11px; color:var(--accent); }
        @media (max-width:800px) { .gk .body { grid-template-columns:1fr; } .gk nav { position:static; height:auto; border-right:none; border-bottom:1px solid var(--line); } .gk .row, .gk .split .row { grid-template-columns:1fr; gap:6px; } .gk .from { justify-content:flex-start; } .gk .entry, .gk .entry .grid, .gk .entry .grids { flex-wrap:wrap; flex-shrink:1; } .gk table { display:block; overflow:auto; } .gk .top { flex-wrap:wrap; } }
        """;
}
