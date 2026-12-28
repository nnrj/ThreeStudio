use std::collections::HashSet;

fn on_clean() {
    let trim = value("trim") != 0;
    let skip = value("skipBlank") != 0;
    let unique = value("unique") != 0;
    let source = text("input");
    let mut seen = HashSet::new();
    let mut lines = Vec::new();
    for line in source.lines() {
        let line = if trim { line.trim() } else { line };
        if skip && line.trim().is_empty() { continue; }
        if unique && !seen.insert(line) { continue; }
        lines.push(line);
    }
    if value("sortLines") != 0 { lines.sort_unstable(); }
    set_text("output", &lines.join("\r\n"));
    set_text("summary", &format!("整理结果  ·  {} 行", lines.len()));
    enable("replace", true);
}

fn on_replace() {
    set_text("input", &text("output"));
    focus("input");
}
