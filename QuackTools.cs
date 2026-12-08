using System;
using MelonLoader;
using QuackAPI.Plugins;
using UnityEngine;
using QuackTools.UI;

[assembly: MelonInfo(typeof(QuackTools.Bootstrap), "QuackTools", "0.1.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackTools
{
    public sealed class Bootstrap : MelonMod, IQuackPlugin
    {
        private AdminMenu? _menu;
        private bool _attempted;
        private bool _registered;
        private bool _inputFailed;
        private bool _guiFailed;

        string IQuackPlugin.Id => "QuackTools";

        public override void OnInitializeMelon()
        {
            // The API may initialize after us. Give the other duck a chance to wake up.
            LoggerInstance.Msg("Waiting for QuackAPI.");
        }

        public override void OnUpdate()
        {
            if (!_attempted && PluginRegistry.IsReady)
            {
                _attempted = true;
                _registered = PluginRegistry.Register(this);
                if (!_registered)
                {
                    LoggerInstance.Error("Unable to register QuackTools with QuackAPI.");
                }
            }

            if (!_registered || _menu == null || _inputFailed)
            {
                return;
            }

            try
            {
                if (Input.GetKeyDown(KeyCode.F8))
                {
                    _menu.Toggle();
                }
            }
            catch (Exception exception)
            {
                _inputFailed = true;
                _menu.Close();
                LoggerInstance.Error($"F8 input unavailable: {exception}");
            }
        }

        public override void OnGUI()
        {
            if (_menu == null || _guiFailed)
            {
                return;
            }

            try
            {
                _menu.Draw();
            }
            catch (Exception exception)
            {
                // One broken panel should not print a novel at 144 FPS.
                _guiFailed = true;
                _menu.Close();
                LoggerInstance.Error($"Admin menu failed: {exception}");
            }
        }

        void IQuackPlugin.OnEnable()
        {
            _menu = new AdminMenu();
            LoggerInstance.Msg("QuackTools ready. Press F8 to open the administration menu.");
        }

        void IQuackPlugin.OnDisable()
        {
            _menu?.Close();
            _menu = null;
            _registered = false;
        }

        public override void OnDeinitializeMelon()
        {
            if (_registered)
            {
                PluginRegistry.Unregister("QuackTools");
            }

            _menu?.Close();
            _menu = null;
        }
    }
}
