using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Autodesk.Windows;
using AutoCADConnector.Transport;
using AutoCADConnector.Utils;

namespace AutoCADConnector.UI
{
    public static class ConnectionRibbon
    {
        private static RibbonButton _status;

        public static void BuildWhenReady(WebSocketClient client)
        {
            EventHandler handler = null;
            handler = (sender, args) =>
            {
                try
                {
                    if (!TryBuild(client))
                    {
                        return;
                    }

                    AcadApp.Idle -= handler;
                }
                catch (Exception ex)
                {
                    Logger.Error("Failed to create the MCP ribbon.", ex);
                    AcadApp.Idle -= handler;
                }
            };
            AcadApp.Idle += handler;
        }

        private static bool TryBuild(WebSocketClient client)
        {
            var ribbon = ComponentManager.Ribbon;
            if (ribbon == null)
            {
                return false;
            }

            for (var i = ribbon.Tabs.Count - 1; i >= 0; i--)
            {
                if (ribbon.Tabs[i].Id == "AUTOCAD_MCP_TAB")
                {
                    ribbon.Tabs.RemoveAt(i);
                }
            }

            var tab = new RibbonTab { Title = "MCP", Id = "AUTOCAD_MCP_TAB" };
            ribbon.Tabs.Add(tab);
            var source = new RibbonPanelSource { Title = "Connection" };
            tab.Panels.Add(new RibbonPanel { Source = source });

            ConnectionIcons icons = null;
            try
            {
                icons = ConnectionIcons.Create();
            }
            catch (Exception ex)
            {
                Logger.Warn("Could not load connection icons: " + ex.Message);
            }

            source.Items.Add(CreateButton(
                "Connect",
                "AUTOCAD_MCP_CONNECT",
                icons?.ConnectSmall,
                icons?.ConnectLarge,
                client.RequestListen));
            source.Items.Add(CreateButton(
                "Disconnect",
                "AUTOCAD_MCP_DISCONNECT",
                icons?.DisconnectSmall,
                icons?.DisconnectLarge,
                client.RequestStopListening));

            var tools = new RibbonPanelSource { Title = "Objects" };
            tools.Items.Add(CreateButton(
                "Замена",
                "AUTOCAD_MCP_REPLACE",
                icons?.ReplaceSmall,
                icons?.ReplaceLarge,
                StartReplace));
            tab.Panels.Add(new RibbonPanel { Source = tools });

            _status = CreateButton(
                "Offline",
                "AUTOCAD_MCP_STATUS",
                icons?.OfflineSmall,
                icons?.OfflineLarge,
                null);
            var statusSource = new RibbonPanelSource { Title = "Status" };
            statusSource.Items.Add(_status);
            tab.Panels.Add(new RibbonPanel { Source = statusSource });
            Logger.Info("MCP ribbon built with Connect and Disconnect.");
            client.StatusChanged += (state, listening) =>
            {
                var dispatcher = ribbon.Dispatcher;
                if (dispatcher == null || _status == null)
                {
                    return;
                }

                dispatcher.BeginInvoke(new Action(() => ApplyStatus(icons, state, listening)));
            };

            // The client starts before the ribbon exists, so earlier StatusChanged events
            // were missed. Show the current state; later events are queued after this call.
            ApplyStatus(icons, client.SocketState, client.IsListening);
            return true;
        }

        private static void StartReplace()
        {
            var document = AcadApp.DocumentManager.MdiActiveDocument;
            if (document == null)
            {
                return;
            }

            document.SendStringToExecute("ENTITYREPLACE ", true, false, false);
        }

        private static void ApplyStatus(ConnectionIcons icons, string state, bool listening)
        {
            if (_status == null)
            {
                return;
            }

            ImageSource small;
            ImageSource large;
            string text;
            if (state == "connected" && listening)
            {
                text = "Listening";
                small = icons?.ListeningSmall;
                large = icons?.ListeningLarge;
            }
            else if (state == "connected")
            {
                text = "Connected";
                small = icons?.ConnectedSmall;
                large = icons?.ConnectedLarge;
            }
            else if (state == "connecting")
            {
                text = "Connecting";
                small = icons?.ConnectingSmall;
                large = icons?.ConnectingLarge;
            }
            else
            {
                text = "Offline";
                small = icons?.OfflineSmall;
                large = icons?.OfflineLarge;
            }

            _status.Text = text;
            _status.Image = small;
            _status.LargeImage = large;
            _status.ShowImage = small != null || large != null;
        }

        private static RibbonButton CreateButton(
            string text,
            string id,
            ImageSource small,
            ImageSource large,
            Action action)
        {
            return new RibbonButton
            {
                Text = text,
                ShowText = true,
                ShowImage = small != null || large != null,
                Size = RibbonItemSize.Large,
                Orientation = Orientation.Vertical,
                Image = small,
                LargeImage = large,
                Id = id,
                CommandHandler = action == null ? null : new RibbonAction(action)
            };
        }

        private sealed class RibbonAction : ICommand
        {
            private readonly Action _action;

            public RibbonAction(Action action)
            {
                _action = action;
            }

            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object parameter) => true;

            public void Execute(object parameter) => _action();
        }
    }
}
