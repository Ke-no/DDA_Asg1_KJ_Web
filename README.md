# BYND ARTISAN
**Topic: Engaging consumers with a Singapore Heritage Brand (Bynd Artisan)**

## Introduction
The app provides an interactive design experience inspired by the heritage and craftsmanship of the Singapore brand Bynd Artisan. The app offers an immersive journey into the brand’s history, traditional bookbinding, and customization, making it personalized and special. Users will get crafty and design a pouch in the AR experience while learning about the history of Bynd Artisan.

## Reason of building an app for Bynd Artisan
The app was built to drive product sales by showcasing Bynd Artisan rich heritage, craftsmanship, and customizations. It keeps users engaged through designing of pouches and understanding its heritage, earning bragging rights amoung peers for their dedication through time spent in the app, and take pride in acting as a designer. Each color customization generates a dataset of unique color schemes. Artisans can analyze these trends based on customer demand to create new product colorways and attact more buyers, or picking one of a kind color scheme for a special piece.

## Target Audience
The application is mainly targeted to adults aged 18 and above, although all age groups are welcomed. (Not suitable for age 8 and below)

## Features
### Login (LoginScene)
- Input of email and password.
- Includes buttons for Sign up and Change Password scenes.
- Transitions to the next scene if the Email and Password are correct.
- If the Email or/and Password are entered incorrectly, red error message will appear below the Sign up button.

### Loading Screen (LoadingscreenScene)
- Fade in animation with text displayed before transitioning to the next scene.
- Transitions to the next scene (StartScreenScene).
- Successfully changing the password will bring the user back to the Login page.
- If the Email, and/or Password are entered incorrectly, or blank, red error message will appear below the buttons.

### Start Screen (StartScreenScene)
3 differently colored sticky notes that serve as navigation buttons for each scenes
- Start Experience (Pink Sticky Note), AR Experience 
- View History (Yellow Sticky Note). This feature remains locked until the user completes the AR experience.
- Playtime Leaderboard (Blue Sticky Note)
- Timer feature that shows user total and current session time
- Logout button that navigates back to the login scene

### Start Experience (Horizontals_Animation)
- Upon entering, the user is required to scan a specified image to start the experience.
- After scanning, an animation of differently colored lines appears forming piece along with a golden portal behind the player.
- A pedestral emerges from the ground, and a pop up message appears prompting the user to move it if the position is uncomfortable. The user can then confirm the position by clicking the confirmation button.
- Upon confirming, three parts of a book appear (Cover, Pages, Strings). The user needs to place all three parts into the blue silhouette of the book to form the complete version.
- Once the book is formed, a pop up 4 page history appears. The user can read and go forward and back using the buttons, or exit using the top right button to move on.
- After exiting, the pedestral sinks and rises with three colourless pouches, and users can design them by dragging the colors onto the pouches.
- Users can take their time experimenting with different color combinations. Once they are happy with their design, they click the confirm button to generate a QR code, which they can scan to print their pouch design onto a button badge.
- Users can exit the experience by pressing the button below the QR code.
- The View History feature will be unlocked after an experience is played.

### View History (HistoryScene)
- A top view of the book is shown, allowing users to read the information again after the experience.
- Users can flip backwards and forward using the buttons below the book, which are labeled Back and Next.
- Users can return to the Start Screen by clicking the arrow button in the top left corner.

### Playtime Leaderboard (LeaderboardScene)
- The leaderboard ranks players from 1st to 6th based on the most time spent in the app.
- The data is updated in real time and refreshes every time the scene is entered.
- Players can see how their score compares with others.

### Sign up (SignupScene)
- In this scene, users can create an account using their Email, Name and Password.
- Users can return using the back button or confirm by pressing the Signup button.
- If the Email, Name and/or Password are entered incorrectly, or blank, red error message will appear below the buttons.

### Change Password (ChangePasswordScene)
- In this scene, users can change their account password, by typing in their Email, Current Password and New Password.
- If the Email and Current Password are entered incorrectly, or one of the input are blank, red error message will appear below the buttons.

*Includes background music and button sound effects to make the experience more engaging, immersive and interactive.*

## What the application caters for
The application caters to users who are interest in creativity, design, craftsmanship and learning about the history of Bynd Artisan.

## Objectives
### For our App
- Introduce users to the background and heritage of Bynd Artisan.
- Allow users to unlock their creativity skills through pouch customisation.
- Provide an engaging experience through interactive elements rather than only displaying historical information.
- Implement a timer to power competitive gameplay.

### For our Database
- Record player statistics, gameplay duration and AR experience completion to monitor traffic, peak hours, and seasonal activity.
- Record the latest color codes designed by our users to spot emerging trends.

### Game flow
<img width="665" height="365" alt="image" src="https://github.com/user-attachments/assets/c52ab960-63a7-4721-a1d8-36afcab4476f" />

## Firebase Data information
User UID: Unique identifier for each user.
- PlayerInfo (Parent)
  - experienceCompleted: Status of completion (false if not completed)
  - pouchColours: Colors for each sizes pouch
    - big
    - medium
    - small
- Email: Used for identification purposes as well as sending out promotional campaigns, rewards, gift and vouchers.
- Name: Used for identification purposes and to display on leaderboards.
- playerStatistics (Parent)
 - experienceVisits: Monitors AR visit counts to gauge content relevance and engagement.
 - lastSessionSeconds: Records the duration (in seconds) of a player’s most recent session to help evaluate session length    - and calculate average playtime trends.
 - loginAmount: Monitors user log in volume to identify traffic trends, track return rates, and schedule major experience
   updates during peak activity months/seasons.
 - numberofChangePassword: Tracks password update fequency to monitor account security health and detect unusual account activity.
 - totalPlaytimeSeconds: Tracks a player’s cumulative time (in seconds) spend in game, allowing them to showcase their dedication and milestones to friends.

## Assets Done
**Software used: Blender**
- Created book parts
- Created pouches for all sizes
- Created image for hero animation

  <img width="378" height="385" alt="image" src="https://github.com/user-attachments/assets/f6de3b3c-dea6-44d6-a0ae-c773b25a578f" />

## Credits
**For References, Font, Textures, Assets, Codes, Dashboard layout, Images, Audio**
- https://www.byndartisan.com/
- https://fonts.google.com/
- https://fonts.google.com/specimen/Fraunces?preview.script=Latn
- https://assetstore.unity.com/packages/3d/environments/simple-modular-pillars-255707
- https://sketchfab.com/3d-models/lowpoly-humming-bird-animated-abc35c5c30fc44c282188c3065a6daf0
- https://pixabay.com/
- https://pixabay.com/sound-effects/search/happy/?pagi=4&theme=musical
- https://pixabay.com/sound-effects/search/mouse%20click%20sound/?theme=musical
- https://pixabay.com/sound-effects/search/flipping%20paper/?theme=musical
- https://www.flaticon.com/free-icon/left-arrow_9297090?term=back+button&page=1&position=23&origin=tag&related_id=9297090
- https://www.flaticon.com/free-icon/logout_1828479?k=1796016517515&log-in=google
- https://chatgpt.com/
- https://claude.ai/login
- https://www.w3schools.com/
- https://www.canva.com/
- https://www.google.com/search?sca_esv=87b2053941078ac5&sxsrf=AKL5yDi9TBu6ImdBX_JM__Kexg7Mc90OeA:1796913896213&udm=2&fbs=ACAhTvwdifjn2dKXmjtOfBxVFl_koHVe5RLSnJlTH2QYaq_YVdbYfq_upmJPcFgYr-v9gSRTUnh-muZtbqht3PpqS7LwaP2DxwyqhB5JYFZPXxalasWX_GF3-hHzsDlR3g-ivOJiqBU1KIZRR9HEKAVrcT2x3WTRVAZ7rRB8jA1BNqqTf70vjX7Spera3FGBtbjd8eHIMcOL5pPI7geKpuS-vrWIqFFY4g&q=bynd+artisan+logo&sa=X&ved=2ahUKEwjT0ubzicmYAxXiwzgGHXGfGmIQtKgLegQIFBAB&biw=2400&bih=1181&dpr=0.8#sv=CAMSOhoyKhBlLUNqV0ZOUzNtMnRoNVBNMg5DaldGTlMzbTJ0aDVQTToOa1J6dFlvSjAxSW9yZ00gBDgAUAIYByDk7vw3OgBKCBACGAEgAigB
- https://www.capcut.com/tools/desktop-video-editor?download_channel=google&utm_medium=sem&utm_source=googleadwords_int&utm_campaign=brand&pid=359289&af_c_id=23785647737&adset_id=201485901968&ad_id=806557226072&placement=&keyword=capcut&targetid=kwd-930861613828&matchtype=b&gad_source=1&gad_campaignid=23785647737&gbraid=0AAAAACROvhmdm_hFjSL1OQh7ldqkQwb3g&gclid=Cj0KCQiAofnYBhCxARIsANRuMWsyVTsjE9hcP_x5isQlH7z0Nh8S12HhlBjQyUxXRxp7R7_J21Uqer4aAs_UEALw_wcB

