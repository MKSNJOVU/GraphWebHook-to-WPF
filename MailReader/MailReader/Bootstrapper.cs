using System.Windows;
using System.Windows.Threading;
using Caliburn.Micro;
using MailReader.Configuration;
using MailReader.MVVM.ViewModels;
using MailReader.Services;

namespace MailReader;

public sealed class Bootstrapper : BootstrapperBase
{
    private readonly SimpleContainer _container = new();
    private MailFunctionClient? _functionClient;

    public Bootstrapper()
    {
        Initialize();
    }

    protected override void Configure()
    {
        _container.Instance(_container);

        _container.Singleton<IWindowManager, WindowManager>();
        _container.Singleton<IEventAggregator, EventAggregator>();

        _container.PerRequest<ShellViewModel>();
    }

    // async void is required by the Caliburn.Micro override; failures surface via OnUnhandledException.
    protected override async void OnStartup(object sender, StartupEventArgs e)
    {
        AppSettings settings;
        try
        {
            settings = AppSettings.Load();
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "MailReader – configuration error", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Shutdown(1);
            return;
        }

        _functionClient = new MailFunctionClient(settings);
        _container.Instance(settings);
        _container.Instance<IMailFunctionClient>(_functionClient);

        await DisplayRootViewForAsync<ShellViewModel>();
    }

    protected override void OnExit(object sender, EventArgs e)
    {
        _functionClient?.Dispose();
        base.OnExit(sender, e);
    }

    protected override void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "MailReader – unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override object GetInstance(Type service, string key) => _container.GetInstance(service, key);

    protected override IEnumerable<object> GetAllInstances(Type service) => _container.GetAllInstances(service);

    protected override void BuildUp(object instance) => _container.BuildUp(instance);
}
