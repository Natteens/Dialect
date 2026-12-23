using Unity.GraphToolkit.Editor;

namespace Dialect.Editor.Utils
{
    public static class NodeUtility
    {
        public static T GetInputPortValue<T>(IPort port)
        {
            T value = default;
            if (port == null) return value;

            if (!port.IsConnected)
            {
                port.TryGetValue(out value);
                return value;
            }

            switch (port.FirstConnectedPort.GetNode())
            {
                case IVariableNode variableNode:
                    variableNode.Variable.TryGetDefaultValue(out value);
                    break;
                case IConstantNode constantNode:
                    constantNode.TryGetValue(out value);
                    break;
            }
            return value;
        }
    }
}
