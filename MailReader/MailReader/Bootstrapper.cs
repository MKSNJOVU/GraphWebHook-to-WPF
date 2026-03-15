using Caliburn.Micro;
using MailReader.MVVM.ViewModels;
using System.Windows;

namespace MailReader
{
    public class Bootstrapper : BootstrapperBase
    {
        // 1. Create the Dependency Injection container
        private SimpleContainer _container = new();

        public Bootstrapper()
        {
            Initialize();
        }

        // 2. Configure the container
        protected override void Configure()
        {
            _container.Instance(_container);

            // Register standard Caliburn Micro services
            _container.Singleton<IWindowManager, WindowManager>();
            _container.Singleton<IEventAggregator, EventAggregator>();

            // REGISTER YOUR VIEWMODEL HERE!
            _container.PerRequest<ShellViewModel>();
        }

        // 3. The launch command
        protected override async void OnStartup(object sender, StartupEventArgs e)
        {
            // Add this tripwire!
            //MessageBox.Show("Bootstrapper is firing!");
            // If you get an error here, change it to DisplayRootViewFor<ShellViewModel>() for older Caliburn versions
            await DisplayRootViewForAsync<ShellViewModel>();
        }

        // 4. These three overrides just tell Caliburn how to use our _container
        protected override object GetInstance(Type service, string key)
        {
            return _container.GetInstance(service, key);
        }

        protected override IEnumerable<object> GetAllInstances(Type service)
        {
            return _container.GetAllInstances(service);
        }

        protected override void BuildUp(object instance)
        {
            _container.BuildUp(instance);
        }
    }
}