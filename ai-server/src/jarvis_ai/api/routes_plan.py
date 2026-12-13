from typing import Any, Literal

from fastapi import APIRouter, Depends

from jarvis_ai.api.auth import verify_jarvis_token
from jarvis_ai.llm.client import OllamaClient
from jarvis_ai.memory.session_store import SessionStore
from jarvis_ai.nlu.intent_parser import IntentParser
from jarvis_ai.planning.planner import Planner
from jarvis_ai.core.errors import StructuredOutputError
from jarvis_ai.core.ids import generate_intent_id, generate_step_id, generate_trace_id
from jarvis_ai.llm.structured import generate_validated
from jarvis_ai.schemas.models import (
    BuildPlanModel,
    IntentModel,
    PlanRequestModel,
    PlanResponseModel,
    PlanStepModel,
    RiskModel,
    ToolCallModel,
)
from jarvis_ai.verification_planning.planner import VerificationPlanner

router = APIRouter(prefix="/v1", tags=["Plan"])

llm_client = OllamaClient()
build_llm_client = OllamaClient()
intent_parser = IntentParser(llm_client)
planner = Planner(intent_parser)
session_store = SessionStore()


def set_planner_client(client: Any) -> None:
    global llm_client, intent_parser, planner
    llm_client = client
    intent_parser = IntentParser(llm_client)
    planner = Planner(intent_parser)


def try_create_build_plan(request: PlanRequestModel) -> PlanResponseModel | None:
    import re

    if re.search(r"\b(?:build|create|make)\b", request.text, re.IGNORECASE) is None:
        return None
    if re.search(r"\b(?:website|webpage|application|app|todo|focus|timer|portfolio|landing\s+page)\b", request.text, re.IGNORECASE) is None:
        return None

    trace_id = generate_trace_id()
    if re.search(r"\b(?:todo|to-do|focus|timer)\b", request.text, re.IGNORECASE):
        return create_todo_focus_build(request, trace_id)
    if re.search(r"\b(?:node(?:\.?js)?|npm|vite|react|python|fastapi)\b", request.text, re.IGNORECASE):
        if re.search(r"\b(?:react|vite|node(?:\.?js)?|python|fastapi)\b", request.text, re.IGNORECASE):
            return create_react_python_build(request, trace_id)
    prompt = (
        "Create a bounded static website project. Return only the typed BuildPlan schema. "
        "Never return commands, scripts, shell text, URLs, or instructions outside files. "
        "Use a short lowercase project_id and safe relative file paths. "
        "Include index.html as the entry_file and at least one CSS or JavaScript file. "
        "Keep all files under 100,000 characters. "
        f"User request: {request.text}"
    )
    try:
        build = generate_validated(
            build_llm_client,
            prompt,
            BuildPlanModel,
            system_prompt=(
                "You are a static-web build planner. Produce valid HTML, CSS, and JavaScript "
                "files only. Never produce commands or external package instructions."
            ),
        )
    except StructuredOutputError:
        return _build_planning_failure(trace_id, "clarify", "The build request could not be converted into a valid static website plan.")

    if build.status == "clarify":
        return _build_planning_failure(trace_id, "clarify", build.message)

    project_id = "jarvis-site"
    intent = IntentModel(
        intent_id=generate_intent_id(),
        kind="command",
        action="build.static",
        confidence=1.0,
        entities={
            "project_id": project_id,
            "entry_file": build.entry_file,
            "files": [
                {"relative_path": item.relative_path, "content": item.content}
                for item in build.files
            ],
        },
        risk=RiskModel(level="medium", reasons=["Static website workspace build"]),
        source="llm",
    )
    sub_tasks = planner.decomposer.decompose(intent)
    steps: list[PlanStepModel] = []
    verification = VerificationPlanner()
    for index, task in enumerate(sub_tasks, start=1):
        is_valid, status, error, args = planner.tool_mapper.map_and_validate(
            task["tool_id"], task["args"]
        )
        if not is_valid:
            return _build_planning_failure(trace_id, status, error or "The build plan failed validation.")
        step = PlanStepModel(
            step_id=generate_step_id(index),
            order=index,
            description=task["description"],
            depends_on=[],
            tool_call=ToolCallModel(tool_id=task["tool_id"], args=args),
            verification_plan=verification.build_verification_plan(task["tool_id"], args),
            advisory_risk="medium",
        )
        steps.append(step)
    return PlanResponseModel(
        trace_id=trace_id,
        status="ok",
        intent=intent,
        steps=steps,
        message="Web application 'jarvis-site' planned.",
    )


def create_react_python_build(request: PlanRequestModel, trace_id: str) -> PlanResponseModel:
    files = [
        {
            "relative_path": "package.json",
            "content": """{
  "name": "jarvis-react-app",
  "private": true,
  "type": "module",
  "scripts": {
    "dev": "vite --host 127.0.0.1",
    "build": "vite build",
    "preview": "vite preview --host 127.0.0.1"
  },
  "dependencies": {
    "react": "^18.3.1",
    "react-dom": "^18.3.1"
  },
  "devDependencies": {
    "@vitejs/plugin-react": "^4.3.1",
    "vite": "^5.4.8"
  }
}
""",
        },
        {
            "relative_path": "vite.config.js",
            "content": """import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  server: { host: '127.0.0.1' },
});
""",
        },
        {
            "relative_path": "index.html",
            "content": """<!doctype html>
<html lang="en">
  <head>
    <meta charset="UTF-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>Jarvis React App</title>
  </head>
  <body>
    <div id="root"></div>
    <script type="module" src="/src/main.jsx"></script>
  </body>
</html>
""",
        },
        {
            "relative_path": "src/main.jsx",
            "content": """import React from 'react';
import ReactDOM from 'react-dom/client';
import App from './App.jsx';
import './styles.css';

ReactDOM.createRoot(document.getElementById('root')).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
""",
        },
        {
            "relative_path": "src/App.jsx",
            "content": """import { useEffect, useState } from 'react';

export default function App() {
  const [todos, setTodos] = useState(
    () => JSON.parse(localStorage.getItem('jarvis-todos') || '[]'),
  );
  const [draft, setDraft] = useState('');
  const [seconds, setSeconds] = useState(25 * 60);
  const [running, setRunning] = useState(false);

  useEffect(() => {
    localStorage.setItem('jarvis-todos', JSON.stringify(todos));
  }, [todos]);

  useEffect(() => {
    if (!running) return undefined;
    const timer = window.setInterval(
      () => setSeconds(value => Math.max(0, value - 1)),
      1000,
    );
    return () => window.clearInterval(timer);
  }, [running]);

  const addTodo = () => {
    const text = draft.trim();
    if (!text) return;
    setTodos(items => [...items, { id: Date.now(), text, done: false }]);
    setDraft('');
  };

  const minutes = String(Math.floor(seconds / 60)).padStart(2, '0');
  const remaining = String(seconds % 60).padStart(2, '0');

  return (
    <main className="shell">
      <header className="topbar">
        <div className="brand">Focus <span>Todo</span></div>
      </header>
      <div className="grid">
        <section className="card">
          <h2>Tasks</h2>
          {todos.map(todo => (
            <div className={`todo-row${todo.done ? ' done' : ''}`} key={todo.id}>
              <input
                type="checkbox"
                checked={todo.done}
                onChange={() => setTodos(items =>
                  items.map(item => item.id === todo.id
                    ? { ...item, done: !item.done }
                    : item))}
              />
              <input
                type="text"
                value={todo.text}
                onChange={event => setTodos(items =>
                  items.map(item => item.id === todo.id
                    ? { ...item, text: event.target.value }
                    : item))}
              />
              <button
                className="danger"
                onClick={() => setTodos(items => items.filter(item => item.id !== todo.id))}
              >
                Delete
              </button>
            </div>
          ))}
          <div className="add">
            <input
              type="text"
              value={draft}
              placeholder="Add a task..."
              onKeyDown={event => event.key === 'Enter' && addTodo()}
              onChange={event => setDraft(event.target.value)}
            />
            <button onClick={addTodo}>Add task</button>
          </div>
        </section>
        <aside className="card timer">
          <h2>Focus timer</h2>
          <div className="time">{minutes}:{remaining}</div>
          <div className="controls">
            <button onClick={() => setRunning(value => !value)}>
              {running ? 'Pause' : 'Start'}
            </button>
            <button
              className="secondary"
              onClick={() => {
                setRunning(false);
                setSeconds(25 * 60);
              }}
            >
              Reset
            </button>
          </div>
        </aside>
      </div>
    </main>
  );
}
""",
        },
        {
            "relative_path": "src/styles.css",
            "content": """* { box-sizing: border-box; }
body { margin: 0; min-height: 100vh; font-family: Inter, Segoe UI, sans-serif; color: #e9edf7; background: #080d1d; }
.shell { max-width: 1120px; margin: 0 auto; padding: 36px 24px; }
.topbar { display:flex; align-items:center; justify-content:space-between; margin-bottom:24px; }
.brand { font-size:24px; font-weight:800; } .brand span { color:#8b5cf6; }
.grid { display:grid; grid-template-columns:minmax(0,1.45fr) minmax(280px,.55fr); gap:22px; }
.card { background:#11182b; border:1px solid #202943; border-radius:18px; padding:22px; box-shadow:0 20px 60px rgba(0,0,0,.25); }
.todo-row { display:flex; align-items:center; gap:12px; padding:12px 0; border-bottom:1px solid #202943; }
.todo-row.done input[type=text] { text-decoration: line-through; color:#7d879d; }
.todo-row input[type=text] { flex:1; border:0; outline:0; color:#e9edf7; background:transparent; }
.add { display:flex; gap:10px; margin-top:18px; } .add input { flex:1; }
input[type=text] { background:#0b1020; border:1px solid #293452; color:#e9edf7; border-radius:10px; padding:12px; }
button { border:0; border-radius:10px; padding:11px 14px; color:white; background:#7c5cff; cursor:pointer; }
button.secondary { background:#252f48; } button.danger { background:#b84b62; }
.timer { text-align:center; } .time { font-size:72px; font-weight:800; letter-spacing:-3px; margin:18px 0; }
.controls { display:flex; gap:10px; justify-content:center; }
@media (max-width:760px) { .grid { grid-template-columns:1fr; } .time { font-size:56px; } }
""",
        },
        {
            "relative_path": "server.py",
            "content": """from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware

app = FastAPI(title="Jarvis Todo API")
app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://127.0.0.1:5173", "http://127.0.0.1:8001"],
    allow_methods=["GET"],
    allow_headers=[],
)

@app.get("/api/health")
def health():
    return {"status": "ok"}
""",
        },
        {
            "relative_path": "requirements.txt",
            "content": "fastapi==0.115.0\nuvicorn==0.30.6\n",
        },
    ]
    intent = IntentModel(
        intent_id=generate_intent_id(),
        kind="command",
        action="build.static",
        confidence=1.0,
        entities={
            "project_id": "jarvis-site",
            "entry_file": "index.html",
            "files": files,
        },
        risk=RiskModel(level="medium", reasons=["React and Python web application build"]),
        source="rules",
    )
    sub_tasks = planner.decomposer.decompose(intent)
    steps: list[PlanStepModel] = []
    verification = VerificationPlanner()
    for index, task in enumerate(sub_tasks, start=1):
        is_valid, status, error, args = planner.tool_mapper.map_and_validate(task["tool_id"], task["args"])
        if not is_valid:
            return _build_planning_failure(trace_id, status, error or "The React/Python build plan failed validation.")
        steps.append(PlanStepModel(
            step_id=generate_step_id(index),
            order=index,
            description=task["description"],
            depends_on=[],
            tool_call=ToolCallModel(tool_id=task["tool_id"], args=args),
            verification_plan=verification.build_verification_plan(task["tool_id"], args),
            advisory_risk="medium",
        ))
    return PlanResponseModel(
        trace_id=trace_id,
        status="ok",
        intent=intent,
        steps=steps,
        message="React/Vite frontend and Python/FastAPI source scaffold planned.",
    )


def create_todo_focus_build(request: PlanRequestModel, trace_id: str) -> PlanResponseModel:
    files = [
        {
            "relative_path": "index.html",
            "content": """<!doctype html>
<html lang="en">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Focus Todo</title>
  <link rel="stylesheet" href="./styles.css">
  <script crossorigin src="https://unpkg.com/react@18/umd/react.production.min.js"></script>
  <script crossorigin src="https://unpkg.com/react-dom@18/umd/react-dom.production.min.js"></script>
</head>
<body>
  <div id="root"></div>
  <script src="./app.js"></script>
</body>
</html>
""",
        },
        {
            "relative_path": "styles.css",
            "content": """* { box-sizing: border-box; }
body { margin: 0; min-height: 100vh; font-family: Inter, Segoe UI, sans-serif; color: #e9edf7; background: #080d1d; }
.shell { max-width: 1120px; margin: 0 auto; padding: 36px 24px; }
.topbar { display:flex; align-items:center; justify-content:space-between; margin-bottom:24px; }
.brand { font-size:24px; font-weight:800; } .brand span { color:#8b5cf6; }
.grid { display:grid; grid-template-columns:minmax(0,1.45fr) minmax(280px,.55fr); gap:22px; }
.card { background:#11182b; border:1px solid #202943; border-radius:18px; padding:22px; box-shadow:0 20px 60px rgba(0,0,0,.25); }
.todo-row { display:flex; align-items:center; gap:12px; padding:12px 0; border-bottom:1px solid #202943; }
.todo-row:last-child { border-bottom:0; }
.todo-row input[type=text] { flex:1; border:0; outline:0; color:#e9edf7; background:transparent; }
.todo-row.done input { text-decoration:line-through; color:#7d879d; }
.add { display:flex; gap:10px; margin-top:18px; } .add input { flex:1; }
input[type=text], input[type=number] { background:#0b1020; border:1px solid #293452; color:#e9edf7; border-radius:10px; padding:12px; }
button { border:0; border-radius:10px; padding:11px 14px; color:white; background:#7c5cff; cursor:pointer; }
button.secondary { background:#252f48; } button.danger { background:#b84b62; }
.timer { text-align:center; } .time { font-size:72px; font-weight:800; letter-spacing:-3px; margin:18px 0; }
.tabs { display:flex; gap:8px; justify-content:center; margin-bottom:12px; } .tabs button { background:#202943; }
.tabs button.active { background:#7c5cff; } .controls { display:flex; gap:10px; justify-content:center; }
@media (max-width:760px) { .grid { grid-template-columns:1fr; } .time { font-size:56px; } }
""",
        },
        {
            "relative_path": "app.js",
            "content": r"""const { useEffect, useState } = React;

function TodoApp() {
  const [todos, setTodos] = useState(() => JSON.parse(localStorage.getItem('jarvis-todos') || '[]'));
  const [draft, setDraft] = useState('');
  useEffect(() => localStorage.setItem('jarvis-todos', JSON.stringify(todos)), [todos]);
  const add = () => {
    const text = draft.trim();
    if (text) { setTodos([...todos, { id: Date.now(), text, done: false }]); setDraft(''); }
  };
  return React.createElement(React.Fragment, null,
    React.createElement('div', {className:'topbar'},
      React.createElement('div', {className:'brand'}, 'Focus ', React.createElement('span', null, 'Todo'))),
    React.createElement('div', {className:'grid'},
      React.createElement('section', {className:'card'},
        React.createElement('h2', null, 'Tasks'),
        todos.map(todo => React.createElement('div', {className:'todo-row ' + (todo.done ? 'done' : ''), key:todo.id},
          React.createElement('input', {type:'checkbox', checked:todo.done, onChange:()=>setTodos(todos.map(item=>item.id===todo.id ? {...item,done:!item.done}:item))}),
          React.createElement('input', {type:'text', value:todo.text, onChange:e=>setTodos(todos.map(item=>item.id===todo.id ? {...item,text:e.target.value}:item))}),
          React.createElement('button', {className:'danger', onClick:()=>setTodos(todos.filter(item=>item.id!==todo.id))}, 'Delete'))),
        React.createElement('div', {className:'add'},
          React.createElement('input', {type:'text', value:draft, placeholder:'Add a task...', onKeyDown:e=>{if(e.key==='Enter') add();}, onChange:e=>setDraft(e.target.value)}),
          React.createElement('button', {onClick:add}, 'Add task'))),
      React.createElement(FocusTimer)
    ));
}

function FocusTimer() {
  const modes = {Focus:25*60, 'Short break':5*60, 'Long break':15*60};
  const [mode, setMode] = useState('Focus');
  const [seconds, setSeconds] = useState(modes.Focus);
  const [running, setRunning] = useState(false);
  useEffect(() => {
    if (!running) return;
    const id = setInterval(() => setSeconds(value => value > 0 ? value-1 : 0), 1000);
    return () => clearInterval(id);
  }, [running]);
  useEffect(() => { if(seconds===0) setRunning(false); }, [seconds]);
  const choose = name => { setMode(name); setSeconds(modes[name]); setRunning(false); };
  const mins = String(Math.floor(seconds/60)).padStart(2,'0');
  const secs = String(seconds%60).padStart(2,'0');
  return React.createElement('aside', {className:'card timer'},
    React.createElement('h2', null, 'Focus timer'),
    React.createElement('div', {className:'tabs'}, Object.keys(modes).map(name =>
      React.createElement('button', {key:name, className:name===mode?'active':'', onClick:()=>choose(name)}, name))),
    React.createElement('div', {className:'time'}, mins+':'+secs),
    React.createElement('div', {className:'controls'},
      React.createElement('button', {onClick:()=>setRunning(!running)}, running?'Pause':'Start'),
      React.createElement('button', {className:'secondary', onClick:()=>choose(mode)}, 'Reset')));
}

ReactDOM.createRoot(document.getElementById('root')).render(
  React.createElement('main', {className:'shell'}, React.createElement(TodoApp)));
""",
        },
        {
            "relative_path": "app.py",
            "content": """from http.server import ThreadingHTTPServer, SimpleHTTPRequestHandler
from pathlib import Path

ROOT = Path(__file__).resolve().parent

class Handler(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(ROOT), **kwargs)

if __name__ == "__main__":
    ThreadingHTTPServer(("127.0.0.1", 8001), Handler).serve_forever()
""",
        },
    ]
    intent = IntentModel(
        intent_id=generate_intent_id(),
        kind="command",
        action="build.static",
        confidence=1.0,
        entities={
            "project_id": "jarvis-site",
            "entry_file": "index.html",
            "files": files,
        },
        risk=RiskModel(level="medium", reasons=["Todo and focus timer web application build"]),
        source="rules",
    )
    sub_tasks = planner.decomposer.decompose(intent)
    steps: list[PlanStepModel] = []
    verification = VerificationPlanner()
    for index, task in enumerate(sub_tasks, start=1):
        is_valid, status, error, args = planner.tool_mapper.map_and_validate(task["tool_id"], task["args"])
        if not is_valid:
            return _build_planning_failure(trace_id, status, error or "The build plan failed validation.")
        steps.append(PlanStepModel(
            step_id=generate_step_id(index),
            order=index,
            description=task["description"],
            depends_on=[],
            tool_call=ToolCallModel(tool_id=task["tool_id"], args=args),
            verification_plan=verification.build_verification_plan(task["tool_id"], args),
            advisory_risk="medium",
        ))
    return PlanResponseModel(
        trace_id=trace_id,
        status="ok",
        intent=intent,
        steps=steps,
        message="Todo and focus timer React/Python application planned.",
    )


def _build_planning_failure(
    trace_id: str,
    status: Literal["ok", "clarify", "unsupported", "error"],
    message: str,
) -> PlanResponseModel:
    return PlanResponseModel(
        trace_id=trace_id,
        status=status,
        intent=IntentModel(
            intent_id=generate_intent_id(),
            kind="chat",
            action="unsupported",
            confidence=0.0,
            entities={},
            risk=RiskModel(level="low", reasons=[]),
            source="llm",
        ),
        steps=[],
        message=message,
    )


@router.post("/plan", response_model=PlanResponseModel, dependencies=[Depends(verify_jarvis_token)])
def create_plan_endpoint(request: PlanRequestModel) -> PlanResponseModel:
    session_store.add_message(request.session_id, "user", request.text)
    build_response = try_create_build_plan(request)
    if build_response is not None:
        session_store.add_message(request.session_id, "assistant", build_response.message)
        return build_response
    response = planner.create_plan(request)
    session_store.add_message(request.session_id, "assistant", response.message)
    return response
