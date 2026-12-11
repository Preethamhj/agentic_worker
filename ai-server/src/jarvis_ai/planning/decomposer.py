from typing import Any

from jarvis_ai.registry.loader import get_tool_registry
from jarvis_ai.schemas.models import IntentModel
from jarvis_ai.setup.catalog import PackageCatalog


class Decomposer:

    def __init__(self) -> None:
        self.registry = get_tool_registry()

    def decompose(self, intent: IntentModel) -> list[dict[str, Any]]:
        """Decomposes an intent into sub-step tool invocations."""
        if intent.action == "unsupported":
            return []

        if intent.action == "setup.package":
            package_id = str(intent.entities.get("package_id", "")).strip()
            package = PackageCatalog.default().resolve(package_id)
            if package is None:
                return []
            if not package.execution_enabled:
                return []
            install_path = f"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.package_id}"
            steps = [
                {
                    "tool_id": "setup.install_archive",
                    "args": {
                        "package_id": package.package_id,
                        "archive_url": package.archive_url,
                        "archive_sha256": package.archive_sha256,
                        "install_path": install_path,
                    },
                    "description": f"Download and install catalog package {package.display_name} {package.version}.",
                }
            ]
            if package.adds_user_path:
                steps.append(
                    {
                        "tool_id": "setup.add_user_path",
                        "args": {
                            "package_id": package.package_id,
                            "path": f"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.package_id}\\bin",
                        },
                        "description": f"Add {package.display_name} bin directory to the current user's PATH.",
                        "depends_on": [1],
                    }
                )
            steps.append(
                {
                    "tool_id": "setup.verify_install",
                    "args": {
                        "package_id": package.package_id,
                        "install_path": install_path,
                    },
                    "description": f"Independently verify catalog package {package.display_name}.",
                    "depends_on": [len(steps)],
                }
            )
            return steps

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
