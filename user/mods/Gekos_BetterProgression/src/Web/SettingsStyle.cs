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
        .gk input, .gk select, .gk textarea { font:inherit; color:var(--text); background:#101216; border:1px solid var(--line); border-radius:6px; padding:5px 8px; min-width:0; }
        .gk input[type=number] { width:92px; }
        .gk input[type=checkbox] { appearance:none; flex:none; width:36px; height:20px; padding:0; border-radius:10px; background:#3a404a; border:none; position:relative; cursor:pointer; margin:0; }
        .gk input[type=checkbox]::after { content:""; position:absolute; top:3px; left:3px; width:14px; height:14px; border-radius:50%; background:#c9ced6; transition:left .12s; }
        .gk input[type=checkbox]:checked { background:var(--accent); }
        .gk input[type=checkbox]:checked::after { left:19px; background:#1a1710; }
        .gk :focus-visible { outline:2px solid var(--accent); outline-offset:2px; }
        .gk .dim { color:var(--dim); }
        .gk .grow { flex:1; }

        .gk .head { position:sticky; top:0; z-index:40; }
        .gk .restart { display:flex; flex-wrap:wrap; justify-content:center; gap:2px 12px; padding:10px 20px; background:var(--accent); color:#1b1503; font-size:15px; line-height:22px; }
        .gk .body { --bar:0px; } .gk .body.waiting { --bar:42px; }
        .gk .top { display:flex; align-items:center; gap:10px; padding:10px 20px; background:var(--panel); border-bottom:1px solid var(--line); }
        .gk .top a { color:var(--dim); text-decoration:none; }
        .gk .top a:hover { color:var(--text); }
        .gk .vibe-switch { display:flex; align-items:center; gap:9px; padding:5px 10px 5px 14px; margin-right:8px; border:1px solid var(--vibe); border-radius:18px; color:var(--vibe); font-weight:600; cursor:pointer; }
        .gk .vibe-switch.on { background:#b79be82e; color:#dccdf7; box-shadow:0 0 14px #b79be840; }
        .gk .vibe-switch input:checked { background:var(--vibe); }
        .gk .dev-switch { display:flex; align-items:center; gap:9px; padding:5px 10px 5px 14px; border:1px solid var(--line); border-radius:18px; color:var(--dim); font-weight:600; cursor:pointer; }
        .gk .dev-switch.on { border-color:var(--bad); color:var(--bad); } .gk .dev-switch input:checked { background:var(--bad); }
        .gk .dev { padding:12px 14px; margin-bottom:16px; border:1px solid var(--bad); border-radius:8px; background:var(--panel); } .gk .dev p { margin:6px 0 0; color:var(--dim); }
        .gk .dev .line { display:flex; flex-wrap:wrap; align-items:center; gap:10px; } .gk .dev .edit { margin-top:10px; }
        .gk .vibe-switch .tip { border-color:currentColor; color:inherit; font-weight:400; }
        .gk .body { display:grid; grid-template-columns:246px minmax(0,1fr); }
        .gk nav { position:sticky; top:calc(55px + var(--bar)); align-self:start; height:calc(100vh - 55px - var(--bar)); overflow:auto; padding:14px 10px; border-right:1px solid var(--line); }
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
        .gk .off > .group, .gk .off > .alone, .gk .off > .containers, .gk header + .off { opacity:.5; }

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

        .gk .explained { position:relative; cursor:help; text-decoration:underline dotted; text-underline-offset:3px; }
        .gk .tip { position:relative; flex:none; width:16px; height:16px; border-radius:50%; border:1px solid var(--dim); color:var(--dim); font-size:11px; line-height:14px; text-align:center; cursor:help; }
        .gk .tip.alias { width:auto; border-radius:8px; padding:0 6px; white-space:nowrap; }
        .gk .tip.vibe { width:auto; border-radius:8px; padding:0 6px; border-color:var(--vibe); color:var(--vibe); white-space:nowrap; }
        .gk .tip > span, .gk .explained > span { display:none; position:absolute; z-index:30; left:50%; top:22px; transform:translateX(-30%); width:max-content; max-width:430px; padding:9px 12px; background:#2b3039; border:1px solid #454c58; border-radius:6px; color:var(--text); font-size:13px; font-weight:400; line-height:1.45; text-align:left; white-space:pre-line; box-shadow:0 6px 20px #0008; }
        .gk .top .tip > span { transform:translateX(-85%); }
        .gk .tip:hover > span, .gk .tip:focus > span, .gk .explained:hover > span, .gk .explained:focus > span { display:block; }
        .gk .explained > span { left:0; transform:none; font-style:normal; }
        .gk .tip code, .gk .explained code { display:block; margin-top:6px; color:var(--dim); font-size:12px; }

        .gk .values { display:flex; flex-wrap:wrap; align-items:center; gap:7px; }
        .gk .pair { display:inline-flex; align-items:center; gap:7px; }
        .gk .pair input[type=number] { width:76px; }
        .gk .checks { display:grid; grid-template-columns:repeat(auto-fill,minmax(165px,1fr)); gap:9px 14px; } .gk .checks input[type=checkbox] { appearance:auto; width:17px; height:17px; background:none; accent-color:var(--accent); } .gk .checks input[type=checkbox]::after { content:none; } .gk .checks label { display:flex; align-items:center; gap:9px; cursor:pointer; } .gk .checks label:has(:disabled) { opacity:.55; cursor:help; } .gk .row:has(.checks) > .value { grid-column:1/-1; grid-row:2; } .gk .checks + p { margin:14px 0 6px; }
        .gk .slots { display:flex; flex-wrap:wrap; gap:14px; }
        .gk .slots label { display:grid; gap:3px; }
        .gk .slots input[type=number] { width:76px; }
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
        .gk .buff { display:flex; flex-wrap:wrap; align-items:center; gap:2px 8px; min-width:0; }
        .gk .buff .id { overflow-wrap:anywhere; }
        .gk .buff .dim { flex-basis:100%; font-size:12.5px; }
        .gk .from-skill { padding:0 7px; border:1px solid var(--line); border-radius:8px; color:var(--dim); font-size:11.5px; line-height:16px; white-space:nowrap; }
        .gk .from-skill.none { border-style:dashed; font-style:italic; }
        .gk .entry .values { flex:2 1 240px; }

        .gk .picker { position:relative; display:inline-block; }
        .gk .picker input { width:210px; }
        .gk .picker ul { position:absolute; z-index:35; top:34px; left:0; width:400px; max-width:80vw; max-height:320px; overflow:auto; margin:0; padding:4px; list-style:none; background:#2b3039; border:1px solid #454c58; border-radius:6px; box-shadow:0 6px 20px #0008; }
        .gk .picker li button { width:100%; text-align:left; background:none; border:none; display:flex; justify-content:space-between; gap:10px; }
        .gk .picker li button:hover, .gk .picker li button.on { background:#39404b; }
        .gk .picker ul.wide { width:520px; }
        .gk .picker .from-skill { border-color:#5b6372; }
        .gk .picker li .dim { font-size:12px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .picker .more { position:sticky; bottom:-4px; margin:4px -4px -4px; padding:4px; background:#2b3039; border-top:1px solid #454c58; }
        .gk .picker .none { padding:5px 12px; color:#ff8f7d; }

        .gk .button { display:inline-block; font:inherit; color:var(--text); background:var(--raised); border:1px solid var(--line); border-radius:6px; padding:5px 12px; cursor:pointer; text-decoration:none; }
        .gk .button:hover { border-color:var(--dim); }
        .gk .button input[type=file] { position:absolute; width:1px; height:1px; opacity:0; padding:0; }
        .gk .create { display:flex; flex-wrap:wrap; align-items:center; gap:10px 16px; padding:12px 14px; background:#15181c; border-bottom:1px solid var(--line); }
        .gk .create label { display:inline-flex; align-items:center; gap:8px; }
        .gk .create .wide { width:380px; max-width:60vw; }
        .gk .layer { display:flex; gap:12px; align-items:center; padding:9px 14px; }
        .gk .layer p { margin:1px 0 0; color:var(--dim); white-space:pre-line; }
        .gk .layer.pinned { padding:13px 16px; background:var(--raised); }
        .gk .layer.pinned.yours { background:#263441; box-shadow:inset 4px 0 var(--mine); }
        .gk .layer.pinned:last-child { border-radius:0 0 7px 7px; box-shadow:inset 4px 0 #777e89; }
        .gk .place { flex:none; font-size:12px; color:var(--dim); }
        .gk .tray { display:grid; gap:7px; padding:10px 26px 14px; background:#101216; box-shadow:inset 0 4px 8px #0006, inset 0 -4px 8px #0006; }
        .gk .tray h4 { margin:0; color:var(--preset); } .gk .tray h4 span { margin-left:8px; font-weight:400; color:var(--dim); }
        .gk .tray .empty { margin:0; padding:12px; border:1px dashed var(--line); border-radius:7px; color:var(--dim); text-align:center; }
        .gk .layer.active { background:#1d2a2b; border:1px solid #35524f; border-radius:7px; box-shadow:0 2px 5px #0006; user-select:none; }
        .gk .edit { display:grid; gap:8px; user-select:text; } .gk .edit label { display:grid; gap:3px; color:var(--dim); }
        .gk .edit input, .gk .edit textarea { width:100%; } .gk .edit textarea { resize:vertical; }
        .gk .available { max-width:1100px; margin:26px 0 30px; }
        .gk .available > header { display:flex; align-items:center; margin-bottom:9px; } .gk .available h3 { font-size:16px; }
        .gk .available > div { display:grid; grid-template-columns:repeat(auto-fill,minmax(380px,1fr)); gap:10px; }
        .gk .available .layer { align-items:flex-start; border:1px dashed #434a56; border-radius:8px; }
        .gk .layer.dragged { opacity:.45; }
        .gk .layer.active.above { box-shadow:0 -5px 0 -2px var(--accent); }
        .gk .layer.active.below { box-shadow:0 5px 0 -2px var(--accent); }
        .gk .use { flex:none; width:28px; height:28px; padding:0; font-size:18px; line-height:1; color:var(--dim); }
        .gk .use:hover { color:var(--bad); }
        .gk .use.add, .gk .use.add:hover { color:var(--good); border-color:var(--good); }
        .gk .handle { cursor:grab; color:var(--dim); font-size:18px; padding:4px 6px; touch-action:none; }
        .gk .handle:active { cursor:grabbing; }

        .gk .modules { display:grid; grid-template-columns:repeat(auto-fill,minmax(290px,1fr)); gap:10px; max-width:1100px; margin-top:10px; }
        .gk .modules article { padding:10px 12px; background:var(--panel); border:1px solid var(--line); border-radius:8px; }
        .gk .modules article.off p, .gk .modules article.off .link { opacity:.55; }
        .gk .modules header { display:flex; justify-content:space-between; align-items:center; }
        .gk .modules .link { color:var(--text); font-weight:600; }
        .gk .modules p { margin:6px 0 0; color:var(--dim); font-size:13px; }

        .gk .pen { display:inline-block; margin-left:6px; color:var(--bad); font-size:13px; font-weight:400; cursor:pointer; opacity:.75; } .gk .pen:hover, .gk .pen:focus { opacity:1; }
        .gk .text-editor { position:fixed; z-index:70; right:20px; bottom:20px; width:min(560px, calc(100vw - 40px)); display:grid; gap:10px; padding:16px; background:#22262e; border:1px solid var(--bad); border-radius:10px; box-shadow:0 12px 40px #000b; }
        .gk .text-editor h3, .gk .text-editor p { margin:0; } .gk .text-editor label { display:grid; gap:4px; color:var(--dim); } .gk .text-editor textarea { resize:vertical; }
        .gk .text-row { display:grid; gap:2px; padding:8px 14px; border-top:1px solid #23272e; white-space:pre-line; } .gk .text-row code { color:var(--dim); font-size:12px; }
        .gk .modifiers .explained { width:fit-content; text-decoration:none; } .gk .modifiers .explained > span { white-space:pre-line; } .gk .modifiers i { font-style:normal; }
        .gk .price { display:inline-flex; align-items:center; gap:7px; } .gk .price input { width:70px; }

        .gk fieldset { border:none; margin:0; padding:0; min-width:0; } .gk fieldset:disabled { opacity:.45; }
        .gk .mod-links { white-space:nowrap; } .gk .mod-links a { color:var(--accent); } .gk .mod-links a + a { margin-left:10px; }
        .gk [data-known-mods] tr td { padding:8px 14px; } .gk [data-known-mods] td:nth-child(2) { white-space:nowrap; }
        .gk .companions header { display:flex; align-items:flex-start; gap:12px; justify-content:space-between; } .gk .companions ul { margin:6px 0 2px; } .gk .notice a { color:var(--accent); }
        .gk .modifiers { width:100%; } .gk .modifiers th { padding:8px 14px 6px; } .gk .modifiers td { padding:7px 14px; border-top:1px solid #23272e; vertical-align:top; }
        .gk .modifiers .number { white-space:nowrap; font-variant-numeric:tabular-nums; } .gk .modifiers .note { display:block; color:var(--accent); font-size:12.5px; }
        .gk .modifiers .missing-points { color:var(--bad); } .gk .modifiers select.changed { border-color:var(--mine); color:var(--mine); }
        .gk header label.dim { display:inline-flex; align-items:center; gap:7px; } .gk .padded { margin:0; padding:10px 14px; } .gk .row .tabs { margin:0; } .gk .row .tabs + .tabs { margin-top:10px; padding-top:10px; border-top:1px solid var(--line); }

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
        .gk .split > .side { position:sticky; top:calc(68px + var(--bar)); align-self:start; max-height:calc(100vh - 82px - var(--bar)); overflow:auto; }
        .gk .side > h3 { margin-bottom:8px; }
        .gk .split > .side > p { margin:3px 0 10px; }
        .gk .split .row { grid-template-columns:minmax(120px,190px) minmax(0,1fr) auto; }
        @media (max-width:1450px) { .gk .split.below > .side { display:block; } .gk .sides { display:flex; } .gk .split { grid-template-columns:minmax(0,1fr); } .gk .split > .side { display:none; position:static; max-height:none; } .gk .split.previewing > .side { display:block; } .gk .split.previewing > .settings { display:none; } }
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
        .gk .offer small { display:block; min-width:0; color:var(--dim); font-size:12px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
        .gk .kind { flex:none; width:15px; height:15px; fill:#9aa5b6; align-self:center; }
        .gk .tooltip .kind { width:17px; height:17px; margin-right:7px; vertical-align:-2px; }
        .gk .level h5 { margin:9px 0 3px; padding:7px 4px 0; border-top:1px solid var(--line); font-size:12px; font-weight:600; color:var(--dim); }
        .gk .level h3 + h5 { margin-top:0; }
        .gk .tabs .crafts { margin-left:10px; border-style:dashed; }
        .gk .tooltip .needs { margin-bottom:6px; } .gk .tooltip .needs .dim { margin-right:6px; }
        .gk .offer .summary { color:#b9bfc9; }
        .gk .offer .score { margin-left:auto; flex:none; color:#777e89; font-variant-numeric:tabular-nums; }
        .gk .tooltip { position:fixed; z-index:60; pointer-events:none; padding:12px 14px; background:#22262e; border:1px solid #454c58; border-radius:8px; box-shadow:0 10px 32px #000a; font-size:13px; }
        .gk .tooltip h4 { margin:0; color:var(--text); font-size:14px; }
        .gk .tooltip p { margin:2px 0 0; }
        .gk .tooltip dl { margin:9px 0; }
        .gk .tooltip dl div { display:flex; justify-content:space-between; gap:14px; padding:1px 0; }
        .gk .tooltip dt { color:var(--dim); } .gk .tooltip dd { margin:0; text-align:right; }
        .gk .tooltip .steps { width:100%; border-top:1px solid #3a414d; }
        .gk .tooltip .steps td { padding:2px 0; } .gk .tooltip .steps tr:first-child td { padding-top:8px; }
        .gk .tooltip .steps b { font-weight:600; margin-left:5px; }
        .gk .tooltip .total td { border-top:1px solid #3a414d; font-weight:600; }
        .gk .tooltip .result { border-top:1px solid #3a414d; padding-top:8px; }
        .gk .tooltip .level-line { display:flex; justify-content:space-between; gap:12px; margin-top:4px; color:var(--dim); }
        .gk .tooltip .level-line b { color:var(--accent); font-size:14px; white-space:nowrap; }
        .gk .number { text-align:right; font-variant-numeric:tabular-nums; white-space:nowrap; }
        .gk .was { color:var(--dim); text-decoration:line-through; margin-right:6px; } .gk h4 .tag { margin-left:6px; } .gk .layer b + .dim { margin-left:6px; } .gk .grid .was { text-decoration:none; font-size:12px; }
        .gk .facts td, .gk .facts th { padding:3px 14px 3px 0; vertical-align:top; }
        .gk .facts td.number:last-child, .gk .facts th.number:last-child { padding-right:0; }
        .gk .facts th.number { text-align:right; }
        .gk .facts tr + tr td { border-top:1px solid #23272e; }
        .gk .facts.wide { width:100%; }
        .gk .card, .gk .cards article, .gk .stashes article { padding:10px 12px; background:var(--panel); border:1px solid var(--line); border-radius:8px; }
        .gk .card { margin-bottom:12px; }
        .gk .card h4, .gk .cards h4, .gk .stashes h4 { margin:0 0 6px; color:var(--text); font-size:13px; }
        .gk .chart { position:relative; color:var(--text); }
        .gk .chart svg { display:block; width:100%; }
        .gk .chart text { fill:var(--dim); font-size:12px; font-variant-numeric:tabular-nums; }
        .gk .chart text.end { fill:var(--text); font-weight:600; }
        .gk .chart .gridline { stroke:#2b3038; stroke-width:1; } .gk .chart .cross { stroke:#59616e; stroke-width:1; }
        .gk .chart .series { fill:none; stroke-width:2; stroke-linejoin:round; stroke-linecap:round; }
        .gk .chart circle { stroke:var(--bg); stroke-width:2; }
        .gk .legend { display:flex; gap:18px; margin:0 0 6px; color:var(--dim); }
        .gk .legend i, .gk .readout i { display:inline-block; width:16px; height:0; border-top:2px solid; vertical-align:middle; margin-right:7px; }
        .gk .readout { position:absolute; top:8px; pointer-events:none; padding:8px 11px; background:#22262e; border:1px solid #454c58; border-radius:6px; box-shadow:0 6px 20px #0008; font-size:13px; white-space:nowrap; }
        .gk .readout p { margin:3px 0 0; } .gk .readout b { margin-right:6px; }
        .gk details { margin-top:10px; } .gk summary { cursor:pointer; color:var(--dim); }
        .gk .cards { display:grid; grid-template-columns:repeat(auto-fit,minmax(260px,1fr)); gap:10px; }
        .gk .cards .facts { width:100%; }
        .gk .pick { display:inline-flex; align-items:center; gap:8px; margin-bottom:10px; color:var(--dim); }
        .gk .stashes { display:grid; grid-template-columns:repeat(5,minmax(104px,1fr)); gap:8px; overflow-x:auto; }
        .gk .stashes article.starter { border-color:var(--accent); }
        .gk .stashes p { margin:0; } .gk .stashes ul { margin:8px 0 0; padding:7px 0 0; list-style:none; border-top:1px solid var(--line); font-size:13px; }
        .gk .stash { position:relative; width:72px; margin-bottom:8px; }
        .gk .stash .lines { background-color:#0d0f12; background-image:linear-gradient(#3a414d 1px,transparent 1px),linear-gradient(90deg,#3a414d 1px,transparent 1px); background-size:7.2px 7.2px; border:1px solid #59616e; }
        .gk .stash .base { position:absolute; inset:0 -5px auto; border-bottom:2px dashed var(--accent); }
        .gk .tag { font-size:11px; color:var(--accent); }
        @media (max-width:800px) { .gk .body { grid-template-columns:1fr; } .gk nav { position:static; height:auto; border-right:none; border-bottom:1px solid var(--line); } .gk .row, .gk .split .row { grid-template-columns:1fr; gap:6px; } .gk .from { justify-content:flex-start; } .gk .entry, .gk .entry .grid, .gk .entry .grids { flex-wrap:wrap; flex-shrink:1; } .gk table { display:block; overflow:auto; } .gk .top { flex-wrap:wrap; } }
        """;
}
