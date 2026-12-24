using System.ServiceProcess;
using PcSensorStudio.Hardware.Driver;
using PcSensorStudio.SensorService;

// Lancé par Windows comme service (sans argument), ou par l'application, avec l'accord de l'utilisateur, pour s'installer ou se retirer.
switch (args)
{
    case []:
        ServiceBase.Run(new SensorServiceHost());
        return 0;

    case [DriverService.InstallArgument]:
        return (int)ServiceSetup.Install(pawnIoSetup: null);

    case [DriverService.InstallArgument, var pawnIoSetup]:
        return (int)ServiceSetup.Install(pawnIoSetup);

    case [DriverService.UninstallArgument]:
        return (int)ServiceSetup.Uninstall();

    default:
        return (int)SetupResult.Failed;
}
