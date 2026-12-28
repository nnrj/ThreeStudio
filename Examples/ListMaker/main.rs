fn strip_number(s: &str) -> &str {
    let rest = s.trim_start_matches(|c: char| c.is_ascii_digit());
    if rest.len() == s.len() { return s; }
    rest.strip_prefix(". ").unwrap_or(s)
}

fn transform(remove: bool) {
    let source = text("input");
    let skip = value("skip") != 0;
    let mut result = Vec::new();
    for line in source.lines() {
        if skip && line.trim().is_empty() { continue; }
        result.push(if remove { strip_number(line).to_owned() }
                    else { format!("{}. {}", result.len() + 1, line) });
    }
    set_text("output", &result.join("\r\n"));
    set_value("tabs", 1);
    enable("replace", true);
    set_text("status", &format!("已处理 {} 行", result.len()));
}

fn on_generate() { transform(false); }

fn on_tab() {
    set_text("status", if value("tabs") == 0 { "正在编辑原文" } else { "查看结果" });
}

fn on_replace() {
    set_text("input", &text("output"));
    set_value("tabs", 0);
    set_text("status", "已替换原文");
    focus("input");
}

fn command(index: i32) {
    match index {
        0 => transform(false),
        1 => transform(true),
        3 | 4 => { set_value("tabs", index - 3); on_tab(); },
        5 => message("ListMaker · 添加或去掉每行开头的数字编号"),
        _ => ()
    }
}

fn on_menu() { command(value("menu")); }
fn on_tools() { command(value("tools")); }
