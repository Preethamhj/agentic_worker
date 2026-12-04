from jarvis_ai.llm.fake import FakeLlmClient
from jarvis_ai.nlu.intent_parser import IntentParser
from jarvis_ai.planning.planner import Planner
from jarvis_ai.schemas.models import PlanRequestModel


def test_flutter_setup_plan_has_approved_install_then_path_steps() -> None:
    client = FakeLlmClient()
    response = Planner(IntentParser(client)).create_plan(
        PlanRequestModel(session_id="test", text="set up the flutter for my laptop")
    )

    assert response.status == "ok"
    assert [step.tool_call.tool_id for step in response.steps] == [
        "flutter.install_sdk",
        "flutter.add_user_path",
    ]
    assert response.steps[1].depends_on == [response.steps[0].step_id]
    assert response.steps[0].tool_call.args["version"] == "3.50.1"
    assert response.steps[0].tool_call.args["sha256"] == (
        "33c1e3d4dd08f1136ddb9c7976cfd2b0ab20296f1565b78ba176a4cbb4e140eb"
    )
    assert response.steps[1].tool_call.args["path"] == (
        "%LOCALAPPDATA%\\Jarvis\\Tools\\flutter\\bin"
    )
    assert not client.call_history
