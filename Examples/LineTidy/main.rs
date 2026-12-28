use std::collections::HashSet;

fn on_clean() {
    let settings = options();
    let source = text("input");
    let mut seen = HashSet::new();
    let mut lines = Vec::new();
    for line in source.lines() {
        let line = if settings.trim { line.trim() } else { line };
        if settings.skip_blank && line.trim().is_empty() { continue; }
        if settings.unique && !seen.insert(line) { continue; }
        lines.push(line);
    }
    if settings.sort_lines { lines.sort_unstable(); }
    set_text("output", &lines.join("\r\n"));
    set_text("summary", &format!("整理结果  ·  {} 行", lines.len()));
    enable("replace", true);
}

fn on_replace() {
    set_text("input", &text("output"));
    focus("input");
}
