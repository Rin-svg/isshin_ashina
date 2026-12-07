# Coordonnées GPS et Google Maps

## Utilisation

Un administrateur peut saisir, lors de la création d'un trajet, les coordonnées GPS de son point de départ et de son point d'arrivée en degrés décimaux WGS84. Chaque point exige latitude et longitude ensemble ; les plages acceptées sont respectivement -90 à 90 et -180 à 180. Les coordonnées sont facultatives : sans elles, Google Maps reçoit les noms des villes.

Après avoir sélectionné un trajet, « Itinéraire Google Maps » affiche l'itinéraire routier dans la fenêtre de l'application. Microsoft Edge WebView2 Runtime et un accès Internet sont nécessaires pour charger la carte. Aucun abonnement Google Maps Platform ni clé API n'est nécessaire.

## Limites

Cette fonction localise des arrêts configurés et ouvre un itinéraire ; elle ne lit pas la position du véhicule et ne suit pas les bus en temps réel. Le suivi GPS des véhicules exigerait un équipement GPS ou une application mobile, un service de transmission, une politique de consentement et de rétention des positions, et une intégration sécurisée distincte.
