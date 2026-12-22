using Suscripciones.Core.Models;

namespace Suscripciones.App.Services;

/// <summary>Abstrae los cuadros de diálogo para mantener los ViewModels libres de ventanas.</summary>
public interface IDialogService
{
    /// <summary>Muestra el editor de suscripción. Devuelve null si se cancela.</summary>
    Subscription? EditSubscription(Subscription? existing);

    /// <summary>Muestra el editor de tarjeta. Devuelve null si se cancela.</summary>
    PaymentCard? EditCard(PaymentCard? existing);

    /// <summary>Muestra el editor de certificado. Devuelve null si se cancela.</summary>
    Certificate? EditCertificate(Certificate? existing);

    bool Confirm(string title, string message);
    void ShowError(string title, string message);
    void ShowInfo(string title, string message);

    /// <summary>Selector de archivo de imagen. Devuelve la ruta o null.</summary>
    string? PickImage();

    /// <summary>
    /// Editor de región/zoom sobre <paramref name="sourcePath"/>.
    /// Devuelve la ruta de un PNG temporal recortado, o null si se cancela.
    /// </summary>
    string? CropImage(string sourcePath);

    /// <summary>Diálogo para guardar un respaldo (.json o .zip). Devuelve la ruta o null.</summary>
    string? PickExportPath();

    /// <summary>Diálogo para elegir un respaldo (.json o .zip). Devuelve la ruta o null.</summary>
    string? PickImportPath();
}
