namespace RexKeypad;

// The Lua script that reads every session in one `rex do -e` run, so a poll
// costs one process however many sessions and panes there are.
//
// `rex.call` returns nil for a call Rex refuses. A session that closed between
// the list and its read is skipped, and a block that is not a terminal has no
// status. Only a pane with a status gets a key, so only those have their title
// read. Each record carries the time of its status, which is what a receipt
// of the Rex app is matched on. An empty Lua table prints as `{}`, so the reader takes anything that
// is not a JSON array as an empty list.
public static class SnapshotScript
{
    public const string Lua = """
        local function terminal(session_id, block_id, method)
          return rex.call("com.superlogical.terminal." .. method, { session_id = session_id, block_id = block_id }) or {}
        end
        local out = { sessions = {}, app_clients = {} }
        for _, s in ipairs(rex.call("session.list").sessions or {}) do
          local attached = rex.call("session.attach", { session_id = s.session_id })
          if attached and attached.view then
            local session = { session_id = s.session_id, label = s.label, windows = {} }
            for _, w in ipairs(attached.view.windows or {}) do
              local window = { window_id = w.window_id, label = w.label, blocks = {} }
              for _, layer in ipairs(w.layers or {}) do
                for _, b in ipairs(layer.blocks or {}) do
                  local records = {}
                  for _, r in ipairs(terminal(s.session_id, b.block_id, "program_status").records or {}) do
                    records[#records + 1] = { id = r.id, state = r.state, updated_at = r.updated_at }
                  end
                  window.blocks[#window.blocks + 1] = {
                    block_id = b.block_id,
                    label = b.label,
                    title = #records > 0 and terminal(s.session_id, b.block_id, "title").title or nil,
                    records = records,
                  }
                end
              end
              session.windows[#session.windows + 1] = window
            end
            out.sessions[#out.sessions + 1] = session
          end
        end
        for _, c in ipairs((rex.call("client.list", { kinds = { "app" } }) or {}).clients or {}) do
          out.app_clients[#out.app_clients + 1] = {
            client_id = c.client_id,
            platform = c.info and c.info.platform,
            principal_kind = c.principal and c.principal.kind,
            connection_state = c.connection_state,
          }
        end
        return out
        """;
}
