from typing import Any

from jarvis_ai.registry.loader import get_tool_registry
from jarvis_ai.schemas.models import IntentModel


class Decomposer:

    def __init__(self) -> None:
        self.registry = get_tool_registry()

    def decompose(self, intent: IntentModel) -> list[dict[str, Any]]:
        """Decomposes an intent into sub-step tool invocations."""
        if intent.action == "unsupported":
            return []

        if intent.action == "setup.flutter":
            return [
                {
                    "tool_id": "flutter.install_sdk",
                    "args": self._fixed_args("flutter.install_sdk"),
                    "description": "Install the official Flutter 3.50.1 stable SDK archive for the current user.",
                },
                {
                    "tool_id": "flutter.add_user_path",
                    "args": self._fixed_args("flutter.add_user_path"),
                    "description": "Add Flutter's bin folder to the current user's PATH.",
                    "depends_on": [1],
                },
            ]

        # Rules path is deterministic
        return [
            {
                "tool_id": intent.action,
                "args": intent.entities,
                "description": f"Execute action {intent.action}",
            }
        ]

    def _fixed_args(self, tool_id: str) -> dict[str, Any]:
        tool = self.registry.get_tool(tool_id)
        if tool is None:
            return {}
        properties = tool.args_schema.get("properties", {})
        return {
            name: definition["const"]
            for name, definition in properties.items()
            if isinstance(definition, dict) and "const" in definition
        }
