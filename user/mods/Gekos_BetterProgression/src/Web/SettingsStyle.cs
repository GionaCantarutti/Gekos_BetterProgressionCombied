namespace GekosBetterProgression.Web;

public static class SettingsStyle
{
    public const string Css = """
        html, body { margin: 0; background: #14161a; }
        .gk { --bg:#14161a; --panel:#1b1e24; --raised:#242830; --line:#31363f; --text:#e4e6ea; --dim:#9aa1ac; --accent:#d8b765; --mine:#6fb3e8; --good:#7cc48a; --bad:#e58a7a; --vibe:#b79be8;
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

        .gk .top { position:sticky; top:0; z-index:20; display:flex; align-items:center; gap:10px; padding:10px 20px; background:var(--panel); border-bottom:1px solid var(--line); }
        .gk .top a { color:var(--dim); text-decoration:none; }
        .gk .top a:hover { color:var(--text); }
        .gk .body { display:grid; grid-template-columns:236px minmax(0,1fr); }
        .gk nav { position:sticky; top:53px; align-self:start; height:calc(100vh - 53px); overflow:auto; padding:14px 10px; border-right:1px solid var(--line); }
        .gk nav input { width:100%; margin-bottom:10px; }
        .gk nav button { display:flex; align-items:center; gap:8px; justify-content:flex-start; width:100%; text-align:left; background:none; border:none; padding:6px 10px; color:var(--dim); }
        .gk nav button.on { background:var(--raised); color:var(--text); }
        .gk nav button.off > span:first-child { opacity:.55; }
        .gk nav hr { border:none; border-top:1px solid var(--line); margin:10px 0; }
        .gk .count { margin-left:auto; font-size:12px; color:var(--mine); }
        .gk main { padding:22px 26px 80px; min-width:0; }
        .gk .lead { color:var(--dim); max-width:80ch; margin:0 0 16px; white-space:pre-line; }
        .gk .notice { border:1px solid var(--line); border-left:3px solid var(--accent); background:var(--panel); border-radius:6px; padding:9px 13px; margin-bottom:12px; max-width:1100px; }
        .gk .notice.bad { border-left-color:var(--bad); }

        .gk .group { border:1px solid var(--line); border-radius:8px; background:var(--panel); margin:14px 0; max-width:1100px; }
        .gk .group > header { display:flex; align-items:center; gap:8px; padding:10px 14px; border-bottom:1px solid var(--line); }
        .gk .group .group { margin:12px 14px; background:#181b20; }
        .gk .row { display:grid; grid-template-columns:minmax(210px,310px) minmax(0,1fr) 62px; gap:14px; align-items:center; padding:8px 14px; border-top:1px solid #23272e; }
        .gk .row:first-child, .gk header + .row { border-top:none; }
        .gk .row.tall { align-items:start; }
        .gk .split .row { grid-template-columns:minmax(150px,220px) minmax(0,1fr) 56px; }
        .gk .row.inactive .name, .gk .row.inactive > .values { opacity:.5; }
        .gk .row.mine .name { color:var(--mine); }
        .gk .label { display:flex; align-items:center; gap:7px; }

        .gk .tip { position:relative; flex:none; width:16px; height:16px; border-radius:50%; border:1px solid var(--dim); color:var(--dim); font-size:11px; line-height:14px; text-align:center; cursor:help; }
        .gk .tip.vibe { width:auto; border-radius:8px; padding:0 6px; border-color:var(--vibe); color:var(--vibe); }
        .gk .tip > span { display:none; position:absolute; z-index:30; left:50%; top:22px; transform:translateX(-30%); width:max-content; max-width:430px; padding:9px 12px; background:#2b3039; border:1px solid #454c58; border-radius:6px; color:var(--text); font-size:13px; line-height:1.45; text-align:left; white-space:pre-line; box-shadow:0 6px 20px #0008; }
        .gk .tip:hover > span, .gk .tip:focus > span { display:block; }
        .gk .tip code { display:block; margin-top:6px; color:var(--dim); font-size:12px; }

        .gk .values { display:flex; flex-wrap:wrap; align-items:center; gap:7px; }
        .gk .chip { display:inline-flex; align-items:center; gap:4px; padding:2px 4px 2px 10px; background:var(--raised); border:1px solid var(--line); border-radius:14px; }
        .gk .chip button, .gk .x { background:none; border:none; padding:0 6px; color:var(--dim); }
        .gk .chip button:hover, .gk .x:hover { color:var(--bad); }
        .gk .entries { display:grid; gap:6px; }
        .gk .entry { display:flex; align-items:center; gap:8px; padding:6px 8px; background:#15181c; border:1px solid #262b32; border-radius:6px; }
        .gk .entry .key { min-width:190px; flex:1 1 190px; }
        .gk .field { display:inline-flex; align-items:center; gap:6px; color:var(--dim); font-size:13px; }
        .gk .id { color:var(--dim); font-size:12px; }

        .gk .picker { position:relative; display:inline-block; }
        .gk .picker input { width:230px; }
        .gk .picker ul { position:absolute; z-index:25; top:34px; left:0; width:380px; max-height:300px; overflow:auto; margin:0; padding:4px; list-style:none; background:#2b3039; border:1px solid #454c58; border-radius:6px; box-shadow:0 6px 20px #0008; }
        .gk .picker li button { width:100%; text-align:left; background:none; border:none; display:flex; justify-content:space-between; gap:10px; }
        .gk .picker li button:hover { background:#39404b; }

        .gk .preset { display:flex; gap:12px; align-items:start; padding:10px 14px; border-top:1px solid #23272e; }
        .gk .preset:first-of-type { border-top:none; }
        .gk .preset p { margin:2px 0 0; color:var(--dim); white-space:pre-line; }

        .gk .split { display:grid; grid-template-columns:minmax(0,1fr); gap:22px; }
        @media (min-width:1500px) { .gk .split { grid-template-columns:minmax(0,1fr) minmax(0,1fr); } .gk .split > .side { position:sticky; top:66px; align-self:start; max-height:calc(100vh - 80px); overflow:auto; } }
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
        @media (max-width:800px) { .gk .body { grid-template-columns:1fr; } .gk nav { position:static; height:auto; border-right:none; border-bottom:1px solid var(--line); } .gk .row { grid-template-columns:1fr; gap:6px; } .gk .top { flex-wrap:wrap; } }
        """;
}
