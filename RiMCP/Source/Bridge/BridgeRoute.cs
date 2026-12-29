using System;
using System.Collections.Generic;
using RiMCP.Shared;

namespace RiMCP.Bridge
{
    internal sealed class RouteMatch
    {
        public readonly Dictionary<string, string> Values;

        public RouteMatch(Dictionary<string, string> values)
        {
            Values = values;
        }

        public string this[string name]
        {
            get { return Values[name]; }
        }
    }

    internal sealed class BridgeRoute
    {
        public delegate BridgeResponse Handler(BridgeRequest request, RouteMatch match);

        private readonly string[] templateSegments;

        private BridgeRoute(string method, string template, Handler handle)
        {
            Method = method;
            Template = NormalizePath(template);
            Handle = handle;
            templateSegments = SplitPath(Template);
        }

        public string Method { get; private set; }
        public string Template { get; private set; }
        public Handler Handle { get; private set; }
        // The manifest entry this route serves, for its access group and tool name.
        public ToolSpec Spec { get; private set; }

        public static BridgeRoute Get(string template, Handler handle)
        {
            return new BridgeRoute("GET", template, handle);
        }

        public static BridgeRoute Create(ToolSpec spec, Handler handle)
        {
            return new BridgeRoute(spec.Method, spec.PathTemplate, handle) { Spec = spec };
        }

        public static BridgeRoute Put(string template, Handler handle)
        {
            return new BridgeRoute("PUT", template, handle);
        }

        public static BridgeRoute Post(string template, Handler handle)
        {
            return new BridgeRoute("POST", template, handle);
        }

        public static BridgeRoute Delete(string template, Handler handle)
        {
            return new BridgeRoute("DELETE", template, handle);
        }

        public bool MethodMatches(string method)
        {
            return string.Equals(Method, method, StringComparison.OrdinalIgnoreCase);
        }

        public bool TryMatchPath(string path, out RouteMatch match)
        {
            match = null;
            string[] pathSegments = SplitPath(NormalizePath(path));
            if (pathSegments.Length != templateSegments.Length)
            {
                return false;
            }

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < templateSegments.Length; i++)
            {
                string templateSegment = templateSegments[i];
                if (IsCapture(templateSegment))
                {
                    string name = templateSegment.Substring(1, templateSegment.Length - 2);
                    values[name] = Uri.UnescapeDataString(pathSegments[i]);
                    continue;
                }

                if (!string.Equals(templateSegment, pathSegments[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            match = new RouteMatch(values);
            return true;
        }

        // One character per segment, a literal before a capture, so ordering by it puts the most
        // specific of two templates that could match the same path first.
        public string Specificity
        {
            get
            {
                char[] key = new char[templateSegments.Length];
                for (int i = 0; i < templateSegments.Length; i++)
                {
                    key[i] = IsCapture(templateSegments[i]) ? '1' : '0';
                }
                return new string(key);
            }
        }

        // Whether every path the other route is written for also matches this one: same length,
        // and at each place this one captures or has the same literal. Two routes that capture
        // at the same place are the same route twice.
        public bool Covers(BridgeRoute other)
        {
            if (templateSegments.Length != other.templateSegments.Length)
            {
                return false;
            }
            for (int i = 0; i < templateSegments.Length; i++)
            {
                if (!IsCapture(templateSegments[i]) && (IsCapture(other.templateSegments[i]) || !string.Equals(templateSegments[i], other.templateSegments[i], StringComparison.Ordinal)))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsCapture(string segment)
        {
            return segment.Length > 2 && segment[0] == '{' && segment[segment.Length - 1] == '}';
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "/";
            }

            path = path.TrimEnd('/');
            return path.Length == 0 ? "/" : path;
        }

        private static string[] SplitPath(string path)
        {
            string trimmed = path.Trim('/');
            return trimmed.Length == 0 ? new string[0] : trimmed.Split('/');
        }
    }
}
