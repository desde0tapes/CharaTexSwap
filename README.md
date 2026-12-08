# CharaTexSwap

<img width="2057" height="805" alt="tgaewohg142124214" src="https://github.com/user-attachments/assets/78aab044-2235-470e-8958-56bafefedfce" />



BombRush Cyberfunk character deep texture swapper. With Emissions overrider and separate materials swapper.

## DIFFERENCE FROM DRIPREMIX?

I noticed some people including me can't get DripRemix to change its texture's for some or all their characters. So i made this plugin to directly adress that.

It is compatible with Drip Remix though its obviously targeted to players that couldn't get the textures to swap on their characters on DripRemix in the first place.


## HOW TO INSTALL?

Drop the .zip plugin folder of CharaTexSwap inside your plugins folder on your BepInEx profile.

<img width="511" height="457" alt="image" src="https://github.com/user-attachments/assets/24bfe44a-f638-41da-9b81-76149d194c3d" />

<img width="950" height="611" alt="image" src="https://github.com/user-attachments/assets/07cb708b-c1e9-47aa-9de7-d455db92b0a8" />


After running the game once, in the config folder a new CharaTexSwap folder will be created.

<img width="949" height="609" alt="image" src="https://github.com/user-attachments/assets/10fc3942-e67e-4223-96d8-4f3781db94a4" />

This is where you will create your texture folders for each character !

<img width="947" height="610" alt="image" src="https://github.com/user-attachments/assets/adbfe83e-6f6d-4d92-855a-7af91bc53a7a" />

Loose png's inside each character folder are the ones you toggle with C + PgUp/PgDwn

<img width="951" height="609" alt="image" src="https://github.com/user-attachments/assets/91a04675-c1ac-4874-8101-e5c1efec1dc5" />

Optional emissions will lay in a folder you create as **CharaEmissions**

<img width="947" height="612" alt="image" src="https://github.com/user-attachments/assets/3d1a9482-04a2-4220-9830-42f1b34475da" />

Remember that this requires you a) for the character not have any emissions originally in the spots you want, otherwise the two emissions will merge. or b) requires you to KNOW the texture file name of the emission file the character originally has, you write it in the Emissions Textures to Nuke field and then you reference your custom Emission file.

## Where to get textures?

You can find lots of retexture of BRC characters in GameBanana !

Besides that, if its a port of another game's character for example Gum from Jet Set Radio, you can look for the original texture on the JSR wiki, alter it, and see if it matches the one from the BRC crewboom port. 
Consider that its a hit-and-miss considering some character creators modify or arrange the original textures, making your retextures not match the one used in the CB character. Other examples to find probable matching textures are Models Resource and Sketchfab, specially if you found the exact model of the character you want to swap its textures.

But unless you own any of your characters and / or have access to the exact textures the character you want to change uses, you will not be able to change them and them to look good.

On the other hand, if you are the creator and dont have or dont want access the model texture and rebuild the character, you can use CharaTexSwap to use your textures modified on your character to match perfectly !
