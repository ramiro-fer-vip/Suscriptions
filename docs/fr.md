# Abonnements — Guide d’utilisation (Français)

Application de bureau pour Windows 11 afin de suivre abonnements, dates de paiement ou de renouvellement, expiration des cartes et alertes. Version **1.0.6**.

## Présentation

Le numéro complet de la carte n’est jamais enregistré : seulement le réseau, la banque, les 4 derniers chiffres et l’expiration. Les données restent sur le PC (`%LocalAppData%\Suscripciones\`).

La date affichée dans la liste **n’est pas toujours une fin d’abonnement** :

- Avec **renouvellement automatique**, c’est la date du **prochain paiement / renouvellement** (par ex. le mois suivant pour un forfait mensuel).
- Avec **renouvellement arrêté**, c’est la date à laquelle l’abonnement **se termine**.
- **Lifetime** n’a ni calendrier de paiement ni date d’expiration.

## Écrans

### Abonnements

Liste principale avec résumé (dépense du **mois suivant** séparée par périodicité, actifs, prochain paiement), recherche, filtres d’état et **filtre par carte**.

Chaque ligne affiche image ou initiale, forfait, périodicité, renouvellement, carte, compte, promotions/avantages, prix de la période en cours et jours restants.

Actions rapides :

- Ouvrir le(s) site(s) configuré(s)
- Mettre en pause / reprendre le renouvellement automatique
- Modifier ou supprimer

### Statistiques

En haut : dépenses mensuelles (mois précédent nommé, mois suivant et moyenne). En bas : dépenses annuelles passées. À droite : paiements annuels à venir groupés par mois de prélèvement.

### Cartes

Moyens de paiement (Visa, Mastercard, Diners, American Express ou réseaux ajoutés), avec image optionnelle (recadrable comme pour les abonnements). Associez-les aux abonnements et recevez des alertes avant expiration. Vous pouvez aussi indiquer une **date de début** : l’alerte est placée 11 mois plus tard (modifiable) et peut avoir un message facultatif.

### Certificats

Date d’expiration, alerte (comme les abonnements) et image facultative.

### Alertes

- **Prochaines échéances** : paiements/renouvellements, expirations de cartes, rappels de début de carte et expirations de certificats.
- **Historique** : alertes déjà affichées.
- **Vérifier maintenant** : lance le contrôle immédiatement.

### Attention

Écran dédié à ce qu’il faut regarder tout de suite :

- abonnements, cartes ou certificats **avec alertes actives**, ou
- à **3 jours ou moins** du prochain paiement, de l’expiration ou du rappel de début de carte, **même sans alertes configurées**.

### Paramètres

Préavis et heure par défaut des alertes, alertes cartes, réseaux disponibles, **apparence** (thème système clair/sombre, Midnight Blue, Émeraude, Bleu/Orange électrique, Améthyste ou thèmes perso), devise, démarrage avec Windows, arrière-plan à la fermeture et dossier des données.

**Exporter / importer :** dans Données, vous pouvez enregistrer une sauvegarde **ZIP** (données + images) ou **JSON** (données seules, même format que `data.json`). L’importation **remplace** abonnements, cartes, alertes et paramètres actuels.

## Langue

Drapeau en haut à droite :

1. **Automatique** — langue de Windows (anglais si non prise en charge).
2. Español, English, Italiano, Deutsch, Français.

Le changement est immédiat et enregistré. Il met aussi à jour la zone de notification, les avis, les dialogues et le format des dates et nombres.

## Ajouter ou modifier un abonnement

### Service

- **Abonné à** : nom du service (obligatoire).
- **Souscrit via** : App Store, site, etc.
- **Identifiant ou e-mail** : compte utilisé sur le service.
- **Image** : facultative ; en la choisissant (ou **Ajuster la zone**) faites glisser pour choisir la zone du cadre et zoomez **50 %–250 %** (réduire diminue le sujet ; agrandir montre plus de détail).
- **Sites web** : une ou plusieurs URL (avec libellé). Ouvrez-les depuis la liste via l’icône de lien.

### Forfait

Type de forfait (Pro, Premium…), caractéristiques d’origine et avantages (jetons, crédits, argent ou autre).

### Type d’abonnement

| Type | Comportement |
| --- | --- |
| **Payant** | Prélèvement périodique habituel. |
| **Gratuit** | Sans prélèvement, ou périodes gratuites avant le paiement. |
| **Lifetime** | Paiement unique ; sans renouvellement ni expiration. |
| **Non défini** | Type de paiement pas encore défini. |

### Facturation et dates

- Prix, devise et périodicité (hebdomadaire, bimensuel, mensuel, bimestriel, trimestriel, semestriel, annuel ou personnalisé).
- **Date de souscription**.
- **Échéance / prochain paiement** : par défaut **désactivée et calculée automatiquement** (début + périodicité). Cochez « indiquer manuellement » seulement si vous voulez la fixer vous-même.
- **Renouvellement** : automatique ou arrêté (sans objet pour Lifetime).
- **Carte de paiement** : facultative.

Les prélèvements du 31 sont calculés depuis une date d’ancrage : après un mois court ils peuvent tomber le 28, puis revenir au 31 lorsque le mois le permet.

### Promotions

Vous pouvez en ajouter plusieurs. Types :

1. **% Remise** — pourcentage, durée, et si le prix est **actuel (remisé)** ou **final**
2. **Temps gratuit** — dès le début ou après le premier paiement ; durée ou date de début de paiement
3. **Amélioration de forfait** — forfait pendant la promo (ex. Pro) et après (ex. Basic), avec durée

Ensuite, le **tarif/forfait normal** revient. Liste, info-bulles, **Alertes** et **Attention** montrent le prix/forfait actuel et le suivant.

### Alertes de l’abonnement

- Utiliser la valeur globale (7 jours avant par défaut)
- Jours personnalisés (`7, 3, 1` ; `0` = le jour même)
- Une date précise avant le paiement
- Heure personnalisée
- Désactiver les alertes de date
- **M’alerter si le montant ou le moyen de paiement change** (enregistre une référence date / montant / carte)

## Cartes

Création/modification : image optionnelle, réseau, 4 derniers chiffres, banque, crédit/débit, mois/année d’expiration, date de début avec alerte à 11 mois (message facultatif) et jours de préavis d’expiration.

## Certificats

Nom, émetteur, date d’expiration, alerte et image facultative.

## Arrière-plan

- En fermant la fenêtre (si activé), l’app reste dans l’**icône de la barre des tâches**.
- Clic sur l’icône : ouvrir. Menu : ouvrir, ajouter, vérifier les alertes, quitter.
- Peut **démarrer avec Windows** en arrière-plan.
- Une seule instance : un nouvel lancement ramène la fenêtre existante.

Les alertes apparaissent en bulles. Contrôle environ toutes les 30 s et à la reprise du PC.

## Emplacement des données

`%LocalAppData%\Suscripciones\`

- `data.json` (+ `.bak`)
- `images\`
- `error.log` uniquement en cas d’erreur inattendue

Utilisez `SUSCRIPCIONES_DATA` pour un autre dossier.

## Astuces rapides

1. Forfait mensuel avec renouvellement automatique → la date est le **prochain prélèvement**, pas « quand ça se termine ».
2. Lifetime → pas d’alertes de renouvellement.
3. Promo ou mois gratuits → configurez-les dans **Promotions** ; à la fin, le tarif/forfait normal revient.
4. Utilisez **Attention** comme checklist de l’urgent.
5. Changez de langue avec le drapeau ; pas besoin de redémarrer.
